using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Kese.Application.Auth;
using Kese.Application.Common;
using Kese.Application.Transfers;
using Kese.Application.Wallets;

namespace Kese.ApiTests;

/// <summary>A registered, signed-in user and an HttpClient that sends their token.</summary>
public sealed record TestUser(HttpClient Client, Guid Id, string Email);

public static class ApiTestHelpers
{
    public const string Password = "correct-horse-battery";

    // The API's own JSON rules: camelCase names, enums as text ("TRY").
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    /// <summary>Registers a new user and logs in through the API, like a real client.</summary>
    public static async Task<TestUser> CreateUserAsync(this KeseApiFactory factory)
    {
        var email = $"{Guid.NewGuid():N}@example.com";
        var client = factory.CreateClient();

        var register = await client.PostAsJsonAsync("/api/auth/register", new { email, password = Password });
        await register.ShouldHaveStatus(HttpStatusCode.Created);
        var user = await register.ReadAsync<UserResponse>();

        var login = await client.PostAsJsonAsync("/api/auth/login", new { email, password = Password });
        await login.ShouldHaveStatus(HttpStatusCode.OK);
        var token = await login.ReadAsync<AccessTokenResponse>();

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token.AccessToken);
        return new TestUser(client, user.Id, email);
    }

    public static async Task<WalletResponse> CreateWalletAsync(this TestUser user, string currency = "TRY")
    {
        var response = await user.Client.PostAsJsonAsync("/api/wallets", new { ownerName = "Test", currency });
        await response.ShouldHaveStatus(HttpStatusCode.Created);
        return await response.ReadAsync<WalletResponse>();
    }

    public static async Task<WalletResponse> CreateWalletWithBalanceAsync(this TestUser user, decimal balance, string currency = "TRY")
    {
        var wallet = await user.CreateWalletAsync(currency);
        var deposit = await user.Client.PostAsJsonAsync($"/api/wallets/{wallet.Id}/deposit", new { amount = balance });
        await deposit.ShouldHaveStatus(HttpStatusCode.OK);
        return wallet;
    }

    public static async Task<decimal> BalanceOfAsync(this TestUser owner, Guid walletId)
    {
        var response = await owner.Client.GetAsync($"/api/wallets/{walletId}");
        await response.ShouldHaveStatus(HttpStatusCode.OK);
        return (await response.ReadAsync<WalletResponse>()).Balance;
    }

    public static async Task<PagedResponse<WalletTransactionResponse>> HistoryOfAsync(this TestUser owner, Guid walletId)
    {
        var response = await owner.Client.GetAsync($"/api/wallets/{walletId}/transactions?pageSize=100");
        await response.ShouldHaveStatus(HttpStatusCode.OK);
        return await response.ReadAsync<PagedResponse<WalletTransactionResponse>>();
    }

    public static Task<HttpResponseMessage> SendTransferAsync(
        this TestUser user, Guid fromWalletId, Guid toWalletId, decimal amount, string? idempotencyKey)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/transfers")
        {
            Content = JsonContent.Create(new { fromWalletId, toWalletId, amount })
        };

        if (idempotencyKey is not null)
            request.Headers.Add("Idempotency-Key", idempotencyKey);

        return user.Client.SendAsync(request);
    }

    public static async Task<T> ReadAsync<T>(this HttpResponseMessage response) =>
        await response.Content.ReadFromJsonAsync<T>(Json)
        ?? throw new InvalidOperationException($"The response body was empty (expected {typeof(T).Name}).");

    /// <summary>Like Assert.Equal on the status code, but a failure also shows the response body.</summary>
    public static async Task ShouldHaveStatus(this HttpResponseMessage response, HttpStatusCode expected)
    {
        if (response.StatusCode != expected)
            Assert.Fail(
                $"Expected {(int)expected} {expected}, got {(int)response.StatusCode} {response.StatusCode}. " +
                $"Body: {await response.Content.ReadAsStringAsync()}");
    }

    /// <summary>Errors use the ProblemDetails format (RFC 9457).</summary>
    public static async Task<JsonElement> ShouldBeProblem(this HttpResponseMessage response, HttpStatusCode expected)
    {
        await response.ShouldHaveStatus(expected);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);

        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal((int)expected, problem.GetProperty("status").GetInt32());
        return problem;
    }
}
