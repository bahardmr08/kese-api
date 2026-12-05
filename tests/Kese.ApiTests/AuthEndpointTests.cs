using System.Net;
using System.Net.Http.Json;
using Kese.Application.Auth;

namespace Kese.ApiTests;

public sealed class AuthEndpointTests(KeseApiFactory factory) : IClassFixture<KeseApiFactory>
{
    private readonly HttpClient _anonymous = factory.CreateClient();

    [Fact]
    public async Task Register_returns_201_with_a_location_and_never_the_password()
    {
        var response = await _anonymous.PostAsJsonAsync(
            "/api/auth/register", new { email = "  Ayse@Example.COM ", password = ApiTestHelpers.Password });

        await response.ShouldHaveStatus(HttpStatusCode.Created);
        Assert.Equal("/api/auth/me", response.Headers.Location?.AbsolutePath);

        var body = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain("password", body, StringComparison.OrdinalIgnoreCase);

        var user = await response.ReadAsync<UserResponse>();
        Assert.Equal("ayse@example.com", user.Email); // trimmed and lower-cased
    }

    [Fact]
    public async Task Short_password_is_rejected_with_a_field_error()
    {
        var response = await _anonymous.PostAsJsonAsync(
            "/api/auth/register", new { email = "short@example.com", password = "1234567" });

        var problem = await response.ShouldBeProblem(HttpStatusCode.BadRequest);
        Assert.True(problem.GetProperty("errors").TryGetProperty("Password", out _));
    }

    [Fact]
    public async Task The_same_email_cannot_register_twice()
    {
        var user = await factory.CreateUserAsync();

        // Same address, different case: still the same account.
        var response = await _anonymous.PostAsJsonAsync(
            "/api/auth/register", new { email = user.Email.ToUpperInvariant(), password = ApiTestHelpers.Password });

        await response.ShouldBeProblem(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task Wrong_password_and_unknown_email_get_exactly_the_same_answer()
    {
        var user = await factory.CreateUserAsync();

        var wrongPassword = await _anonymous.PostAsJsonAsync(
            "/api/auth/login", new { email = user.Email, password = "not-the-password" });
        var unknownEmail = await _anonymous.PostAsJsonAsync(
            "/api/auth/login", new { email = "nobody@example.com", password = "not-the-password" });

        var first = await wrongPassword.ShouldBeProblem(HttpStatusCode.Unauthorized);
        var second = await unknownEmail.ShouldBeProblem(HttpStatusCode.Unauthorized);

        // Otherwise the answer would tell an attacker which emails are registered.
        Assert.Equal(first.GetProperty("title").GetString(), second.GetProperty("title").GetString());
        Assert.Equal(first.GetProperty("detail").GetString(), second.GetProperty("detail").GetString());
    }

    [Fact]
    public async Task Me_returns_the_user_the_token_belongs_to()
    {
        var user = await factory.CreateUserAsync();

        var response = await user.Client.GetAsync("/api/auth/me");

        await response.ShouldHaveStatus(HttpStatusCode.OK);
        var me = await response.ReadAsync<UserResponse>();
        Assert.Equal(user.Id, me.Id);
        Assert.Equal(user.Email, me.Email);
    }
}
