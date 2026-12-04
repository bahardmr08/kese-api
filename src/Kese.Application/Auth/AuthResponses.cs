using Kese.Domain.Users;

namespace Kese.Application.Auth;

// The password hash never leaves the application layer.
public sealed record UserResponse(Guid Id, string Email, DateTime CreatedAtUtc)
{
    public static UserResponse From(User user) => new(user.Id, user.Email, user.CreatedAtUtc);
}

public sealed record AccessTokenResponse(string AccessToken, string TokenType, DateTime ExpiresAtUtc);
