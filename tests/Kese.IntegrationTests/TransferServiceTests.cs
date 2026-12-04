using Kese.Application.Common;
using Kese.Application.Transfers;
using Kese.Domain.Common;
using Kese.Domain.Transfers;
using Kese.Domain.Wallets;
using Microsoft.EntityFrameworkCore;

namespace Kese.IntegrationTests;

public sealed class TransferServiceTests : IDisposable
{
    private readonly TestDatabase _database = new();

    private static CreateTransferRequest Request(TestWallet from, TestWallet to, decimal amount) =>
        new() { FromWalletId = from.Id, ToWalletId = to.Id, Amount = amount };

    // A new "HTTP request" every time, made by the given signed-in user.
    private async Task<CreateTransferResult> SendAsync(Guid userId, CreateTransferRequest request, string key)
    {
        await using var db = _database.CreateContext();
        return await TestDatabase.TransferService(db).CreateAsync(userId, request, key, CancellationToken.None);
    }

    [Fact]
    public async Task Transfer_moves_money_and_writes_history_for_both_wallets()
    {
        var from = await _database.CreateWalletAsync(100m);
        var to = await _database.CreateWalletAsync(0m); // another user's wallet

        var result = await SendAsync(from.UserId, Request(from, to, 30m), "key-1");

        Assert.False(result.Replayed);
        Assert.Equal(70m, await _database.BalanceOfAsync(from.Id));
        Assert.Equal(30m, await _database.BalanceOfAsync(to.Id));

        await using var db = _database.CreateContext();
        var lines = await db.WalletTransactions.Where(t => t.TransferId == result.Transfer.Id).ToListAsync();
        Assert.Equal(2, lines.Count);
        Assert.Contains(lines, t => t.WalletId == from.Id && t.Type == TransactionType.TransferOut);
        Assert.Contains(lines, t => t.WalletId == to.Id && t.Type == TransactionType.TransferIn);
    }

    [Fact]
    public async Task Retrying_with_the_same_key_returns_the_first_result_and_moves_no_money()
    {
        var from = await _database.CreateWalletAsync(100m);
        var to = await _database.CreateWalletAsync(0m);
        var request = Request(from, to, 30m);

        var first = await SendAsync(from.UserId, request, "key-1");
        var retry = await SendAsync(from.UserId, request, "key-1"); // e.g. the network dropped the first answer

        Assert.False(first.Replayed);
        Assert.True(retry.Replayed);
        Assert.Equal(first.Transfer, retry.Transfer); // same id, same everything

        Assert.Equal(70m, await _database.BalanceOfAsync(from.Id)); // not 40
        Assert.Equal(30m, await _database.BalanceOfAsync(to.Id));   // not 60

        await using var db = _database.CreateContext();
        Assert.Equal(1, await db.Transfers.CountAsync());
    }

    [Fact]
    public async Task Reusing_a_key_for_a_different_transfer_is_rejected()
    {
        var from = await _database.CreateWalletAsync(100m);
        var to = await _database.CreateWalletAsync(0m);

        await SendAsync(from.UserId, Request(from, to, 30m), "key-1");

        await Assert.ThrowsAsync<IdempotencyKeyMismatchException>(
            () => SendAsync(from.UserId, Request(from, to, 50m), "key-1"));

        Assert.Equal(70m, await _database.BalanceOfAsync(from.Id));
    }

    [Fact]
    public async Task Two_users_can_use_the_same_key_independently()
    {
        var alice = await _database.CreateWalletAsync(100m);
        var bob = await _database.CreateWalletAsync(100m);
        var shop = await _database.CreateWalletAsync(0m);

        var first = await SendAsync(alice.UserId, Request(alice, shop, 10m), "order-1");
        var second = await SendAsync(bob.UserId, Request(bob, shop, 20m), "order-1");

        // Bob's request is not mistaken for a retry of Alice's.
        Assert.False(second.Replayed);
        Assert.NotEqual(first.Transfer.Id, second.Transfer.Id);
        Assert.Equal(30m, await _database.BalanceOfAsync(shop.Id));
    }

    [Fact]
    public async Task Database_accepts_only_one_transfer_per_key_even_if_both_passed_the_check()
    {
        var a = await _database.CreateWalletAsync(100m);
        var b = await _database.CreateWalletAsync(0m);
        var c = await _database.CreateWalletAsync(100m, a.UserId); // same user as a
        var d = await _database.CreateWalletAsync(0m);

        // Request 2 has already looked for "key-1" and found nothing...
        await using var request2 = _database.CreateContext();
        var walletC = await request2.Wallets.SingleAsync(w => w.Id == c.Id);
        var walletD = await request2.Wallets.SingleAsync(w => w.Id == d.Id);
        var second = Transfer.Execute(walletC, walletD, 10m, "key-1", DateTime.UtcNow);
        request2.Transfers.Add(second.Transfer);
        request2.WalletTransactions.AddRange(second.Debit, second.Credit);

        // ...then request 1 from the same user with the same key saves first.
        await SendAsync(a.UserId, Request(a, b, 10m), "key-1");

        // Different wallets, so this is not the Version check: it is the unique index.
        var error = await Assert.ThrowsAsync<ConflictException>(() => request2.SaveChangesAsync());
        Assert.Contains("same time", error.Message);

        Assert.Equal(100m, await _database.BalanceOfAsync(c.Id));
        Assert.Equal(0m, await _database.BalanceOfAsync(d.Id));
    }

    [Fact]
    public async Task Unknown_wallet_is_not_found()
    {
        var from = await _database.CreateWalletAsync(100m);
        var nowhere = new TestWallet(Guid.NewGuid(), Guid.NewGuid());

        await Assert.ThrowsAsync<NotFoundException>(
            () => SendAsync(from.UserId, Request(from, nowhere, 10m), "key-1"));

        Assert.Equal(100m, await _database.BalanceOfAsync(from.Id));
    }

    [Fact]
    public async Task A_failed_transfer_saves_nothing_and_the_key_can_be_used_again()
    {
        var from = await _database.CreateWalletAsync(10m);
        var to = await _database.CreateWalletAsync(0m);

        await Assert.ThrowsAsync<DomainException>(() => SendAsync(from.UserId, Request(from, to, 50m), "key-1"));

        // Only successful transfers are remembered, so after a top-up the same key works.
        await using (var db = _database.CreateContext())
        {
            Assert.Equal(0, await db.Transfers.CountAsync());
            await TestDatabase.WalletService(db).DepositAsync(
                from.UserId, from.Id, new Application.Wallets.AmountRequest { Amount = 40m }, CancellationToken.None);
        }

        var result = await SendAsync(from.UserId, Request(from, to, 50m), "key-1");
        Assert.False(result.Replayed);
        Assert.Equal(0m, await _database.BalanceOfAsync(from.Id));
        Assert.Equal(50m, await _database.BalanceOfAsync(to.Id));
    }

    public void Dispose() => _database.Dispose();
}
