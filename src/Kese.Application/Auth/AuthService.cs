using Kese.Application.Abstractions;
using Kese.Application.Common;
using Kese.Domain.Common;
using Kese.Domain.Users;

namespace Kese.Application.Auth;

public sealed class AuthService(
    IUserRepository users,
    IPasswordHasher passwordHasher,
    ITokenService tokenService,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider)
{
    public async Task<UserResponse> RegisterAsync(RegisterRequest request, CancellationToken cancellationToken)
    {
        var email = User.NormalizeEmail(request.Email);
        var password = request.Password ?? throw new DomainException("Password is required.");

        if (await users.EmailExistsAsync(email, cancellationToken))
            throw new ConflictException("This email is already registered.");

        var user = new User(email, passwordHasher.Hash(password), timeProvider.GetUtcNow().UtcDateTime);
        users.Add(user);

        // Two registrations with the same email at the same moment can both pass the check
        // above; the unique index on Email then rejects the second one (409).
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return UserResponse.From(user);
    }

    public async Task<AccessTokenResponse> LoginAsync(LoginRequest request, CancellationToken cancellationToken)
    {
        var user = await users.GetByEmailAsync(User.NormalizeEmail(request.Email), cancellationToken);

        // The hash check runs even when there is no such user (see IPasswordHasher.Verify),
        // and both failures get the same message: the response must not reveal
        // which emails are registered.
        var passwordMatches = passwordHasher.Verify(user?.PasswordHash, request.Password ?? string.Empty);

        if (user is null || !passwordMatches)
            throw new AuthenticationFailedException("Invalid email or password.");

        return tokenService.CreateAccessToken(user);
    }

    public async Task<UserResponse?> GetAsync(Guid userId, CancellationToken cancellationToken)
    {
        var user = await users.GetByIdAsync(userId, cancellationToken);
        return user is null ? null : UserResponse.From(user);
    }
}
