using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace Kese.ApiTests;

public sealed class OpenApiTests(KeseApiFactory factory) : IClassFixture<KeseApiFactory>
{
    [Fact]
    public async Task Document_requires_a_bearer_token_everywhere_except_register_and_login()
    {
        // The document itself is open in development (no token sent here).
        var response = await factory.CreateClient().GetAsync("/openapi/v1.json");
        await response.ShouldHaveStatus(HttpStatusCode.OK);
        var document = await response.Content.ReadFromJsonAsync<JsonElement>();

        var scheme = document.GetProperty("components").GetProperty("securitySchemes").GetProperty("Bearer");
        Assert.Equal("bearer", scheme.GetProperty("scheme").GetString());
        Assert.NotEqual(0, document.GetProperty("security").GetArrayLength()); // the default for every operation

        var paths = document.GetProperty("paths");

        // An empty "security" list overrides the default: no lock icon in Swagger UI.
        Assert.Equal(0, paths.GetProperty("/api/auth/register").GetProperty("post").GetProperty("security").GetArrayLength());
        Assert.Equal(0, paths.GetProperty("/api/auth/login").GetProperty("post").GetProperty("security").GetArrayLength());

        // Everything else keeps the default.
        Assert.False(paths.GetProperty("/api/auth/me").GetProperty("get").TryGetProperty("security", out _));
        Assert.False(paths.GetProperty("/api/wallets").GetProperty("get").TryGetProperty("security", out _));
    }
}
