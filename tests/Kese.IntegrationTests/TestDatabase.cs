using Kese.Application.Transfers;
using Kese.Application.Wallets;
using Kese.Infrastructure.Persistence;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Kese.IntegrationTests;

/// <summary>
/// A real SQLite database that lives in memory for one test.
/// Every CreateContext() call is like a separate HTTP request: its own DbContext,
/// the same database underneath.
/// </summary>
public sealed class TestDatabase : IDisposable
{
    private readonly SqliteConnection _connection;

    public TestDatabase()
    {
        // An in-memory SQLite database lives as long as this connection is open.
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();

        using var db = CreateContext();
        db.Database.Migrate(); // the same migrations the app uses
    }

    public KeseDbContext CreateContext() =>
        new(new DbContextOptionsBuilder<KeseDbContext>().UseSqlite(_connection).Options);

    public static WalletService WalletService(KeseDbContext db) =>
        new(new WalletRepository(db), new WalletTransactionRepository(db), db, TimeProvider.System);

    public static TransferService TransferService(KeseDbContext db) =>
        new(new WalletRepository(db), new TransferRepository(db), new WalletTransactionRepository(db), db, TimeProvider.System);

    /// <summary>Creates a TRY wallet with the given balance, in its own "request".</summary>
    public async Task<Guid> CreateWalletAsync(decimal balance)
    {
        await using var db = CreateContext();
        var service = WalletService(db);

        var wallet = await service.CreateAsync(
            new CreateWalletRequest { OwnerName = "Test", Currency = Domain.Wallets.Currency.TRY },
            CancellationToken.None);

        if (balance > 0)
            await service.DepositAsync(wallet.Id, new AmountRequest { Amount = balance }, CancellationToken.None);

        return wallet.Id;
    }

    public async Task<decimal> BalanceOfAsync(Guid walletId)
    {
        await using var db = CreateContext();
        return (await db.Wallets.AsNoTracking().SingleAsync(w => w.Id == walletId)).Balance;
    }

    public void Dispose() => _connection.Dispose();
}
