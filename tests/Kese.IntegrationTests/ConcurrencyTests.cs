using Kese.Application.Common;
using Kese.Application.Wallets;
using Microsoft.EntityFrameworkCore;

namespace Kese.IntegrationTests;

// Two "requests" read the same wallet before either one saves.
// This is exactly what happens when two people press the button at the same time.
public sealed class ConcurrencyTests : IDisposable
{
    private readonly TestDatabase _database = new();

    [Fact]
    public async Task Two_withdrawals_that_read_the_same_balance_cannot_both_succeed()
    {
        var (walletId, _) = await _database.CreateWalletAsync(100m);
        var now = DateTime.UtcNow;

        // Both requests see a balance of 100, so both think 80 is fine.
        await using var requestA = _database.CreateContext();
        await using var requestB = _database.CreateContext();
        var walletA = await requestA.Wallets.SingleAsync(w => w.Id == walletId);
        var walletB = await requestB.Wallets.SingleAsync(w => w.Id == walletId);

        requestA.WalletTransactions.Add(walletA.Withdraw(80m, now));
        requestB.WalletTransactions.Add(walletB.Withdraw(80m, now));

        await requestA.SaveChangesAsync();

        // B's UPDATE still carries the old Version, so it matches no row.
        await Assert.ThrowsAsync<ConflictException>(() => requestB.SaveChangesAsync());

        // Without the Version check the balance would be -60 here.
        Assert.Equal(20m, await _database.BalanceOfAsync(walletId));
        await using var check = _database.CreateContext();
        Assert.Equal(1, await check.WalletTransactions.CountAsync(t => t.WalletId == walletId && t.Type == Domain.Wallets.TransactionType.Withdrawal));
    }

    [Fact]
    public async Task Concurrent_deposits_never_lose_money_and_a_retry_succeeds()
    {
        var (walletId, userId) = await _database.CreateWalletAsync(100m);
        var now = DateTime.UtcNow;

        await using var requestA = _database.CreateContext();
        await using var requestB = _database.CreateContext();
        var walletA = await requestA.Wallets.SingleAsync(w => w.Id == walletId);
        var walletB = await requestB.Wallets.SingleAsync(w => w.Id == walletId);

        requestA.WalletTransactions.Add(walletA.Deposit(50m, now));
        requestB.WalletTransactions.Add(walletB.Deposit(50m, now));

        await requestA.SaveChangesAsync();

        // Without the Version check B would write 150 on top of A's 150:
        // two deposits recorded, but only one reaches the balance ("lost update").
        await Assert.ThrowsAsync<ConflictException>(() => requestB.SaveChangesAsync());
        Assert.Equal(150m, await _database.BalanceOfAsync(walletId));

        // Nothing of B was saved, so the client can simply retry.
        await using var retry = _database.CreateContext();
        await TestDatabase.WalletService(retry)
            .DepositAsync(userId, walletId, new AmountRequest { Amount = 50m }, CancellationToken.None);

        Assert.Equal(200m, await _database.BalanceOfAsync(walletId));
    }

    public void Dispose() => _database.Dispose();
}
