using System.Net;
using System.Net.Http.Json;
using Kese.Application.Wallets;
using Kese.Domain.Wallets;

namespace Kese.ApiTests;

public sealed class WalletEndpointTests(KeseApiFactory factory) : IClassFixture<KeseApiFactory>
{
    [Fact]
    public async Task Created_wallet_can_be_fetched_from_its_location_and_currency_travels_as_text()
    {
        var user = await factory.CreateUserAsync();

        var response = await user.Client.PostAsJsonAsync("/api/wallets", new { ownerName = "Ayşe", currency = "TRY" });

        await response.ShouldHaveStatus(HttpStatusCode.Created);
        Assert.Contains("\"currency\":\"TRY\"", await response.Content.ReadAsStringAsync());

        var created = await response.ReadAsync<WalletResponse>();
        var fetched = await user.Client.GetAsync(response.Headers.Location);
        await fetched.ShouldHaveStatus(HttpStatusCode.OK);
        Assert.Equal(created, await fetched.ReadAsync<WalletResponse>());
        Assert.Equal(0m, created.Balance);
    }

    [Theory]
    [InlineData("""{"ownerName":"Ayşe","currency":1}""")]   // a number would quietly mean USD
    [InlineData("""{"ownerName":"Ayşe","currency":"GBP"}""")]
    [InlineData("""{"ownerName":"Ayşe"}""")]                 // missing, not silently TRY
    public async Task Invalid_currency_is_rejected(string json)
    {
        var user = await factory.CreateUserAsync();

        var response = await user.Client.PostAsync(
            "/api/wallets", new StringContent(json, System.Text.Encoding.UTF8, "application/json"));

        await response.ShouldBeProblem(HttpStatusCode.BadRequest);
        Assert.Empty(await user.Client.GetFromJsonAsync<List<WalletResponse>>("/api/wallets", ApiTestHelpers.Json) ?? []);
    }

    [Fact]
    public async Task Deposit_withdraw_and_history_work_end_to_end()
    {
        var user = await factory.CreateUserAsync();
        var wallet = await user.CreateWalletAsync();

        var deposit = await user.Client.PostAsJsonAsync($"/api/wallets/{wallet.Id}/deposit", new { amount = 100m });
        await deposit.ShouldHaveStatus(HttpStatusCode.OK);

        var withdraw = await user.Client.PostAsJsonAsync($"/api/wallets/{wallet.Id}/withdraw", new { amount = 30.50m });
        await withdraw.ShouldHaveStatus(HttpStatusCode.OK);
        Assert.Equal(69.50m, (await withdraw.ReadAsync<WalletTransactionResponse>()).BalanceAfter);

        var tooMuch = await user.Client.PostAsJsonAsync($"/api/wallets/{wallet.Id}/withdraw", new { amount = 1000m });
        var problem = await tooMuch.ShouldBeProblem(HttpStatusCode.BadRequest);
        Assert.Equal("Insufficient balance.", problem.GetProperty("detail").GetString());

        Assert.Equal(69.50m, await user.BalanceOfAsync(wallet.Id));

        var history = await user.HistoryOfAsync(wallet.Id);
        Assert.Equal(2, history.TotalCount); // the rejected withdrawal left no trace
        Assert.Equal(
            [TransactionType.Withdrawal, TransactionType.Deposit], // newest first
            history.Items.Select(t => t.Type));
    }

    [Fact]
    public async Task Page_size_over_the_limit_is_rejected()
    {
        var user = await factory.CreateUserAsync();
        var wallet = await user.CreateWalletAsync();

        var response = await user.Client.GetAsync($"/api/wallets/{wallet.Id}/transactions?pageSize=101");

        await response.ShouldBeProblem(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Another_users_wallet_does_not_exist_for_you()
    {
        var owner = await factory.CreateUserAsync();
        var stranger = await factory.CreateUserAsync();
        var wallet = await owner.CreateWalletWithBalanceAsync(100m);

        // 404 and not 403: a 403 would confirm that the wallet exists.
        await (await stranger.Client.GetAsync($"/api/wallets/{wallet.Id}")).ShouldBeProblem(HttpStatusCode.NotFound);
        await (await stranger.Client.GetAsync($"/api/wallets/{wallet.Id}/transactions")).ShouldBeProblem(HttpStatusCode.NotFound);
        await (await stranger.Client.PostAsJsonAsync($"/api/wallets/{wallet.Id}/deposit", new { amount = 5m }))
            .ShouldBeProblem(HttpStatusCode.NotFound);
        await (await stranger.Client.PostAsJsonAsync($"/api/wallets/{wallet.Id}/withdraw", new { amount = 5m }))
            .ShouldBeProblem(HttpStatusCode.NotFound);

        Assert.Empty(await stranger.Client.GetFromJsonAsync<List<WalletResponse>>("/api/wallets", ApiTestHelpers.Json) ?? []);

        // Positive control: the wallet is there, untouched, for its owner.
        Assert.Equal(100m, await owner.BalanceOfAsync(wallet.Id));
    }
}
