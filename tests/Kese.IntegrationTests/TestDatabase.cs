using Kese.Application.Auth;
using Kese.Application.Transfers;
using Kese.Application.Wallets;
using Kese.Domain.Users;
using Kese.Infrastructure.Authentication;
using Kese.Infrastructure.Persistence;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Kese.IntegrationTests;

public sealed record TestWallet(Guid Id, Guid UserId);

/// <summary>
/// A real SQLite database that lives in memory for one test.
/// Every CreateContext() call is like a separate HTTP request: its own DbContext,
/// the same database underneath.
/// </summary>
public sealed class TestDatabase : IDisposable
{
    public static readonly JwtOptions Jwt = new()
    {
        Issuer = "kese-api",
        Audience = "kese-api",
        SigningKey = "integration-test-signing-key-at-least-32-bytes",
        AccessTokenMinutes = 60
    };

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

    public static AuthService AuthService(KeseDbContext db) =>
        new(
            new UserRepository(db),
            new PasswordHasher(),
            new JwtTokenService(Options.Create(Jwt), TimeProvider.System),
            db,
            TimeProvider.System);

    /// <summary>A user row, without going through registration (faster: no password hashing).</summary>
    public async Task<Guid> CreateUserAsync()
    {
        await using var db = CreateContext();
        var user = new User($"{Guid.NewGuid():N}@example.com", "not-a-real-hash", DateTime.UtcNow);
        db.Users.Add(user);
        await db.SaveChangesAsync();
        return user.Id;
    }

    /// <summary>
    /// Creates a TRY wallet with the given balance, in its own "request".
    /// Without <paramref name="userId"/> the wallet gets a new owner of its own.
    /// </summary>
    public async Task<TestWallet> CreateWalletAsync(decimal balance, Guid? userId = null)
    {
        var owner = userId ?? await CreateUserAsync();

        await using var db = CreateContext();
        var service = WalletService(db);

        var wallet = await service.CreateAsync(
            owner,
            new CreateWalletRequest { OwnerName = "Test", Currency = Domain.Wallets.Currency.TRY },
            CancellationToken.None);

        if (balance > 0)
            await service.DepositAsync(owner, wallet.Id, new AmountRequest { Amount = balance }, CancellationToken.None);

        return new TestWallet(wallet.Id, owner);
    }

    public async Task<decimal> BalanceOfAsync(Guid walletId)
    {
        await using var db = CreateContext();
        return (await db.Wallets.AsNoTracking().SingleAsync(w => w.Id == walletId)).Balance;
    }

    public void Dispose() => _connection.Dispose();
}
