using Kese.Application.Auth;
using Kese.Application.Common;
using Kese.Domain.Users;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.JsonWebTokens;

namespace Kese.IntegrationTests;

public sealed class AuthServiceTests : IDisposable
{
    private readonly TestDatabase _database = new();

    private async Task<UserResponse> RegisterAsync(string email, string password)
    {
        await using var db = _database.CreateContext();
        return await TestDatabase.AuthService(db).RegisterAsync(
            new RegisterRequest { Email = email, Password = password }, CancellationToken.None);
    }

    private async Task<AccessTokenResponse> LoginAsync(string email, string password)
    {
        await using var db = _database.CreateContext();
        return await TestDatabase.AuthService(db).LoginAsync(
            new LoginRequest { Email = email, Password = password }, CancellationToken.None);
    }

    [Fact]
    public async Task Register_then_login_gives_a_token_for_that_user()
    {
        var user = await RegisterAsync("bahar@example.com", "correct horse");

        var token = await LoginAsync("bahar@example.com", "correct horse");

        Assert.Equal("Bearer", token.TokenType);
        Assert.True(token.ExpiresAtUtc > DateTime.UtcNow);
        Assert.Equal(user.Id.ToString(), new JsonWebToken(token.AccessToken).Subject);
    }

    [Fact]
    public async Task The_password_is_stored_only_as_a_hash()
    {
        await RegisterAsync("bahar@example.com", "correct horse");

        await using var db = _database.CreateContext();
        var stored = await db.Users.SingleAsync();
        Assert.DoesNotContain("correct horse", stored.PasswordHash);
    }

    [Fact]
    public async Task Email_is_case_insensitive_for_login_and_for_duplicates()
    {
        await RegisterAsync("Bahar@Example.com", "correct horse");

        await LoginAsync("  bahar@example.COM ", "correct horse"); // does not throw

        await Assert.ThrowsAsync<ConflictException>(() => RegisterAsync("BAHAR@example.com", "another one"));
    }

    [Fact]
    public async Task Wrong_password_and_unknown_email_get_the_same_answer()
    {
        await RegisterAsync("bahar@example.com", "correct horse");

        var wrongPassword = await Assert.ThrowsAsync<AuthenticationFailedException>(
            () => LoginAsync("bahar@example.com", "wrong horse"));
        var unknownEmail = await Assert.ThrowsAsync<AuthenticationFailedException>(
            () => LoginAsync("nobody@example.com", "correct horse"));

        // Nothing in the answer tells which emails are registered.
        Assert.Equal(wrongPassword.Message, unknownEmail.Message);
    }

    [Fact]
    public async Task Two_registrations_with_the_same_email_at_the_same_time_cannot_both_succeed()
    {
        // Request 2 has already checked that the email is free...
        await using var request2 = _database.CreateContext();
        request2.Users.Add(new User("bahar@example.com", "some-hash", DateTime.UtcNow));

        // ...then request 1 registers the same email first.
        await RegisterAsync("bahar@example.com", "correct horse");

        await Assert.ThrowsAsync<ConflictException>(() => request2.SaveChangesAsync());

        await using var db = _database.CreateContext();
        Assert.Equal(1, await db.Users.CountAsync());
    }

    public void Dispose() => _database.Dispose();
}
