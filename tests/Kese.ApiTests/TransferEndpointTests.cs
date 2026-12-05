using System.Net;
using Kese.Application.Transfers;
using Kese.Domain.Wallets;

namespace Kese.ApiTests;

public sealed class TransferEndpointTests(KeseApiFactory factory) : IClassFixture<KeseApiFactory>
{
    [Fact]
    public async Task Transfer_reaches_another_users_wallet_and_both_sides_can_see_it()
    {
        var alice = await factory.CreateUserAsync();
        var bob = await factory.CreateUserAsync();
        var carol = await factory.CreateUserAsync();
        var from = await alice.CreateWalletWithBalanceAsync(100m);
        var to = await bob.CreateWalletAsync();

        var response = await alice.SendTransferAsync(from.Id, to.Id, 40m, "order-1");

        await response.ShouldHaveStatus(HttpStatusCode.Created);
        var transfer = await response.ReadAsync<TransferResponse>();
        Assert.Equal($"/api/transfers/{transfer.Id}", response.Headers.Location?.AbsolutePath);

        Assert.Equal(60m, await alice.BalanceOfAsync(from.Id));
        Assert.Equal(40m, await bob.BalanceOfAsync(to.Id));

        // Sender and receiver can open it; anyone else gets 404.
        await (await alice.Client.GetAsync(response.Headers.Location)).ShouldHaveStatus(HttpStatusCode.OK);
        await (await bob.Client.GetAsync(response.Headers.Location)).ShouldHaveStatus(HttpStatusCode.OK);
        await (await carol.Client.GetAsync(response.Headers.Location)).ShouldBeProblem(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Missing_idempotency_key_is_rejected_and_moves_no_money()
    {
        var alice = await factory.CreateUserAsync();
        var from = await alice.CreateWalletWithBalanceAsync(100m);
        var to = await alice.CreateWalletAsync();

        var response = await alice.SendTransferAsync(from.Id, to.Id, 10m, idempotencyKey: null);

        await response.ShouldBeProblem(HttpStatusCode.BadRequest);
        Assert.Equal(100m, await alice.BalanceOfAsync(from.Id));
    }

    [Fact]
    public async Task Retry_with_the_same_key_returns_the_first_result_and_moves_no_money()
    {
        var alice = await factory.CreateUserAsync();
        var from = await alice.CreateWalletWithBalanceAsync(100m);
        var to = await alice.CreateWalletAsync();

        var first = await alice.SendTransferAsync(from.Id, to.Id, 30m, "retry-key");
        var retry = await alice.SendTransferAsync(from.Id, to.Id, 30m, "retry-key"); // e.g. the first answer got lost

        await first.ShouldHaveStatus(HttpStatusCode.Created);
        await retry.ShouldHaveStatus(HttpStatusCode.Created);
        Assert.False(first.Headers.Contains("Idempotent-Replayed"));
        Assert.Equal("true", retry.Headers.GetValues("Idempotent-Replayed").Single());
        Assert.Equal(await first.ReadAsync<TransferResponse>(), await retry.ReadAsync<TransferResponse>());

        Assert.Equal(70m, await alice.BalanceOfAsync(from.Id)); // not 40
        Assert.Equal(30m, await alice.BalanceOfAsync(to.Id));   // not 60
    }

    [Fact]
    public async Task Same_key_for_a_different_transfer_is_rejected()
    {
        var alice = await factory.CreateUserAsync();
        var from = await alice.CreateWalletWithBalanceAsync(100m);
        var to = await alice.CreateWalletAsync();

        await (await alice.SendTransferAsync(from.Id, to.Id, 30m, "reused-key")).ShouldHaveStatus(HttpStatusCode.Created);

        var response = await alice.SendTransferAsync(from.Id, to.Id, 50m, "reused-key");

        await response.ShouldBeProblem(HttpStatusCode.UnprocessableEntity);
        Assert.Equal(70m, await alice.BalanceOfAsync(from.Id));
    }

    [Fact]
    public async Task Money_cannot_leave_someone_elses_wallet()
    {
        var alice = await factory.CreateUserAsync();
        var mallory = await factory.CreateUserAsync();
        var alicesWallet = await alice.CreateWalletWithBalanceAsync(100m);
        var mallorysWallet = await mallory.CreateWalletAsync();

        var response = await mallory.SendTransferAsync(alicesWallet.Id, mallorysWallet.Id, 100m, "steal");

        var problem = await response.ShouldBeProblem(HttpStatusCode.NotFound);
        Assert.Equal("Source wallet not found.", problem.GetProperty("detail").GetString());
        Assert.Equal(100m, await alice.BalanceOfAsync(alicesWallet.Id));
    }

    [Fact]
    public async Task Different_currencies_cannot_be_mixed()
    {
        var alice = await factory.CreateUserAsync();
        var lira = await alice.CreateWalletWithBalanceAsync(100m, "TRY");
        var dollar = await alice.CreateWalletAsync("USD");

        var response = await alice.SendTransferAsync(lira.Id, dollar.Id, 10m, "fx");

        await response.ShouldBeProblem(HttpStatusCode.BadRequest);
        Assert.Equal(100m, await alice.BalanceOfAsync(lira.Id));
    }

    [Fact]
    public async Task Parallel_transfers_never_overdraw_and_never_lose_money()
    {
        var alice = await factory.CreateUserAsync();
        var bob = await factory.CreateUserAsync();
        var from = await alice.CreateWalletWithBalanceAsync(100m);
        var to = await bob.CreateWalletAsync();

        // Ten requests at the same moment, 30 each, from a balance of 100: at most three can fit.
        var responses = await Task.WhenAll(Enumerable.Range(1, 10)
            .Select(i => alice.SendTransferAsync(from.Id, to.Id, 30m, $"parallel-{i}")));

        // 201 = moved; 409 = another request changed the wallet first (safe to retry);
        // 400 = the balance was no longer enough. Never a 500.
        var statuses = responses.Select(r => r.StatusCode).ToList();
        Assert.All(statuses, s => Assert.Contains(s, new[] { HttpStatusCode.Created, HttpStatusCode.Conflict, HttpStatusCode.BadRequest }));

        var succeeded = statuses.Count(s => s == HttpStatusCode.Created);
        Assert.InRange(succeeded, 1, 3);

        // Whatever the interleaving, the books balance.
        Assert.Equal(100m - 30m * succeeded, await alice.BalanceOfAsync(from.Id));
        Assert.Equal(30m * succeeded, await bob.BalanceOfAsync(to.Id));
        Assert.Equal(succeeded, (await alice.HistoryOfAsync(from.Id)).Items.Count(t => t.Type == TransactionType.TransferOut));
    }
}
