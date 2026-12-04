using Kese.Application.Abstractions;
using Kese.Domain.Wallets;
using Microsoft.EntityFrameworkCore;

namespace Kese.Infrastructure.Persistence;

public sealed class KeseDbContext(DbContextOptions<KeseDbContext> options)
    : DbContext(options), IUnitOfWork
{
    public DbSet<Wallet> Wallets => Set<Wallet>();
    public DbSet<WalletTransaction> WalletTransactions => Set<WalletTransaction>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // Picks up every IEntityTypeConfiguration in this project (WalletConfiguration, ...).
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(KeseDbContext).Assembly);
    }
}
