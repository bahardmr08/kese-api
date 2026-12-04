using Kese.Domain.Users;
using Kese.Infrastructure.Authentication;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Kese.UnitTests.Authentication;

public class JwtTokenServiceTests
{
    private static readonly JwtOptions Settings = new()
    {
        Issuer = "kese-api",
        Audience = "kese-api",
        SigningKey = "test-signing-key-that-is-at-least-32-bytes-long",
        AccessTokenMinutes = 60
    };

    private static readonly User Bahar = new("bahar@example.com", "hash", DateTime.UtcNow);

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    private static JwtTokenService ServiceAt(DateTimeOffset now) =>
        new(Options.Create(Settings), new FixedTimeProvider(now));

    // The same checks the API runs on every request.
    private static Task<TokenValidationResult> ValidateAsync(string token, string signingKey) =>
        new JsonWebTokenHandler().ValidateTokenAsync(token, new TokenValidationParameters
        {
            ValidIssuer = Settings.Issuer,
            ValidAudience = Settings.Audience,
            IssuerSigningKey = new JwtOptions { SigningKey = signingKey }.CreateSigningKey(),
            ValidAlgorithms = [SecurityAlgorithms.HmacSha256]
        });

    [Fact]
    public async Task A_fresh_token_is_valid_and_names_the_user()
    {
        var token = ServiceAt(DateTimeOffset.UtcNow).CreateAccessToken(Bahar).AccessToken;

        var result = await ValidateAsync(token, Settings.SigningKey);

        Assert.True(result.IsValid);
        Assert.Equal(Bahar.Id.ToString(), result.Claims[JwtRegisteredClaimNames.Sub]);
        Assert.Equal(Bahar.Email, result.Claims[JwtRegisteredClaimNames.Email]);
    }

    [Fact]
    public void Token_lifetime_comes_from_the_options()
    {
        var issuedAt = new DateTimeOffset(2026, 12, 5, 10, 0, 0, TimeSpan.Zero);

        var response = ServiceAt(issuedAt).CreateAccessToken(Bahar);

        Assert.Equal("Bearer", response.TokenType);
        Assert.Equal(issuedAt.UtcDateTime.AddMinutes(60), response.ExpiresAtUtc);
    }

    [Fact]
    public async Task An_expired_token_is_rejected()
    {
        // Issued 2 hours ago with a 60-minute lifetime.
        var token = ServiceAt(DateTimeOffset.UtcNow.AddHours(-2)).CreateAccessToken(Bahar).AccessToken;

        var result = await ValidateAsync(token, Settings.SigningKey);

        Assert.False(result.IsValid);
        Assert.IsType<SecurityTokenExpiredException>(result.Exception);
    }

    [Fact]
    public async Task A_token_signed_with_another_key_is_rejected()
    {
        var token = ServiceAt(DateTimeOffset.UtcNow).CreateAccessToken(Bahar).AccessToken;

        var result = await ValidateAsync(token, "a-completely-different-key-also-32-bytes-or-more");

        Assert.False(result.IsValid);
    }

    [Fact]
    public async Task A_token_whose_claims_were_changed_is_rejected()
    {
        var service = ServiceAt(DateTimeOffset.UtcNow);
        var mine = service.CreateAccessToken(Bahar).AccessToken.Split('.');
        var someoneElse = service
            .CreateAccessToken(new User("someone@example.com", "hash", DateTime.UtcNow))
            .AccessToken.Split('.');

        // header.payload.signature: someone else's claims with Bahar's signature.
        var tampered = $"{mine[0]}.{someoneElse[1]}.{mine[2]}";

        var result = await ValidateAsync(tampered, Settings.SigningKey);

        Assert.False(result.IsValid);
    }
}
