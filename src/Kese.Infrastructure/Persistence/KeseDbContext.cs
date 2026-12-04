using Kese.Application.Abstractions;
using Kese.Application.Common;
using Kese.Domain.Transfers;
using Kese.Domain.Users;
using Kese.Domain.Wallets;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Kese.Infrastructure.Persistence;

public sealed class KeseDbContext(DbContextOptions<KeseDbContext> options)
    : DbContext(options), IUnitOfWork
{
    // SQLite error codes: https://www.sqlite.org/rescode.html
    private const int SqliteConstraint = 19;
    private const int SqliteConstraintUnique = 2067;

    public DbSet<User> Users => Set<User>();
    public DbSet<Wallet> Wallets => Set<Wallet>();
    public DbSet<WalletTransaction> WalletTransactions => Set<WalletTransaction>();
    public DbSet<Transfer> Transfers => Set<Transfer>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // Picks up every IEntityTypeConfiguration in this project (WalletConfiguration, ...).
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(KeseDbContext).Assembly);
    }

    // Turns the two "someone else got there first" database errors into ConflictException,
    // so the application layer never has to know about EF Core or SQLite.
    public override async Task<int> SaveChangesAsync(
        bool acceptAllChangesOnSuccess,
        CancellationToken cancellationToken = default)
    {
        try
        {
            return await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
        }
        catch (DbUpdateConcurrencyException ex)
        {
            throw new ConflictException(
                "The wallet was changed by another request at the same time. Nothing was saved; retry the request.",
                ex);
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqliteException
               {
                   SqliteErrorCode: SqliteConstraint,
                   SqliteExtendedErrorCode: SqliteConstraintUnique
               })
        {
            // A unique index said no: the same Idempotency-Key or the same email
            // was saved by another request a moment earlier.
            throw new ConflictException(
                "Another request saved the same data at the same time. Nothing was saved; retry the request.",
                ex);
        }
    }
}
