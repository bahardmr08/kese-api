using System.Net;
using System.Net.Http.Headers;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Kese.Domain.Users;
using Kese.Infrastructure.Authentication;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Kese.ApiTests;

// The whole authentication pipeline, as a client sees it: middleware, token validation,
// fallback policy and the 401 body. Every "rejected" test has a positive control next to it:
// a token that differs in only one thing is accepted, so the 401 is caused by that one thing.
public sealed class SecurityTests(KeseApiFactory factory) : IClassFixture<KeseApiFactory>
{
    private readonly HttpClient _anonymous = factory.CreateClient();

    // The options the running app really uses, not a copy in the test.
    private IOptions<JwtOptions> AppJwtOptions => factory.Services.GetRequiredService<IOptions<JwtOptions>>();

    [Theory]
    [InlineData("GET", "/api/auth/me")]
    [InlineData("GET", "/api/wallets")]
    [InlineData("POST", "/api/wallets")]
    [InlineData("GET", "/api/wallets/00000000-0000-0000-0000-000000000001")]
    [InlineData("POST", "/api/transfers")]
    public async Task Every_endpoint_except_register_and_login_needs_a_token(string method, string path)
    {
        var response = await _anonymous.SendAsync(new HttpRequestMessage(new HttpMethod(method), path));

        await response.ShouldBeProblem(HttpStatusCode.Unauthorized);
        Assert.Equal("Bearer", response.Headers.WwwAuthenticate.Single().Scheme);
    }

    [Fact]
    public async Task Expired_token_is_rejected()
    {
        var fresh = TokenFor(AppJwtOptions, TimeProvider.System);
        var expired = TokenFor(AppJwtOptions, new FixedTimeProvider(DateTimeOffset.UtcNow.AddHours(-2)));

        await (await ListWalletsWith(fresh)).ShouldHaveStatus(HttpStatusCode.OK); // positive control

        var response = await ListWalletsWith(expired);
        await response.ShouldBeProblem(HttpStatusCode.Unauthorized);
        Assert.Contains("expired", response.Headers.WwwAuthenticate.ToString());
    }

    [Fact]
    public async Task Token_signed_with_another_key_is_rejected()
    {
        var app = AppJwtOptions.Value;
        var otherKey = Options.Create(new JwtOptions
        {
            Issuer = app.Issuer,
            Audience = app.Audience,
            SigningKey = "somebody-elses-signing-key-at-least-32-bytes",
            AccessTokenMinutes = app.AccessTokenMinutes
        });

        await (await ListWalletsWith(TokenFor(AppJwtOptions, TimeProvider.System))).ShouldHaveStatus(HttpStatusCode.OK);

        var response = await ListWalletsWith(TokenFor(otherKey, TimeProvider.System));
        await response.ShouldBeProblem(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Changing_the_user_id_inside_a_token_breaks_its_signature()
    {
        var alice = await factory.CreateUserAsync();
        var bob = await factory.CreateUserAsync();
        var token = alice.Client.DefaultRequestHeaders.Authorization!.Parameter!; // the token from login

        await (await GetMeWith(token)).ShouldHaveStatus(HttpStatusCode.OK);

        // Anyone can read and rewrite the payload (it is only base64), but the signature
        // was made over the original payload, so the server notices.
        var parts = token.Split('.');
        var payload = Encoding.UTF8.GetString(Base64UrlEncoder.DecodeBytes(parts[1]));
        var forgedPayload = payload.Replace(alice.Id.ToString(), bob.Id.ToString());
        Assert.NotEqual(payload, forgedPayload);

        var forged = $"{parts[0]}.{Base64UrlEncoder.Encode(forgedPayload)}.{parts[2]}";
        await (await GetMeWith(forged)).ShouldBeProblem(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Unsigned_token_with_alg_none_is_rejected()
    {
        var user = await factory.CreateUserAsync();
        var app = AppJwtOptions.Value;
        var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();

        var header = Base64UrlEncoder.Encode("""{"alg":"none","typ":"JWT"}""");
        var payload = Base64UrlEncoder.Encode(JsonSerializer.Serialize(new
        {
            sub = user.Id.ToString(),
            iss = app.Issuer,
            aud = app.Audience,
            nbf = now - 60,
            exp = now + 3600
        }));

        // Everything a real token has except the signature.
        var response = await GetMeWith($"{header}.{payload}.");

        await response.ShouldBeProblem(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Token_signed_with_another_algorithm_is_rejected_even_with_the_right_key()
    {
        // Positive control: a hand-made token with the app's key and algorithm is accepted,
        // so the only difference in the second request is the algorithm.
        await (await ListWalletsWith(SignWith(SecurityAlgorithms.HmacSha256))).ShouldHaveStatus(HttpStatusCode.OK);

        var response = await ListWalletsWith(SignWith(SecurityAlgorithms.HmacSha384));

        await response.ShouldBeProblem(HttpStatusCode.Unauthorized);
    }

    private string SignWith(string algorithm)
    {
        var jwt = AppJwtOptions.Value;
        return new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = jwt.Issuer,
            Audience = jwt.Audience,
            Subject = new ClaimsIdentity([new Claim(JwtRegisteredClaimNames.Sub, Guid.NewGuid().ToString())]),
            Expires = DateTime.UtcNow.AddMinutes(5),
            SigningCredentials = new SigningCredentials(jwt.CreateSigningKey(), algorithm)
        });
    }

    private Task<HttpResponseMessage> GetMeWith(string token) => SendWith(token, "/api/auth/me");

    // Any signed-in user can list wallets (an empty list is fine), so this needs no registered user.
    private Task<HttpResponseMessage> ListWalletsWith(string token) => SendWith(token, "/api/wallets");

    private Task<HttpResponseMessage> SendWith(string token, string path)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, path);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return _anonymous.SendAsync(request);
    }

    // The app's own token service, so a test changes only the clock or the key.
    private static string TokenFor(IOptions<JwtOptions> options, TimeProvider clock)
    {
        var someone = new User($"{Guid.NewGuid():N}@example.com", "not-used", DateTime.UtcNow);
        return new JwtTokenService(options, clock).CreateAccessToken(someone).AccessToken;
    }

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
