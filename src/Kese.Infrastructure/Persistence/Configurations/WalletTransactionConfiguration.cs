using Kese.Domain.Transfers;
using Kese.Domain.Wallets;
using Kese.Infrastructure.Persistence.Converters;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Kese.Infrastructure.Persistence.Configurations;

public sealed class WalletTransactionConfiguration : IEntityTypeConfiguration<WalletTransaction>
{
    public void Configure(EntityTypeBuilder<WalletTransaction> builder)
    {
        builder.ToTable("WalletTransactions");
        builder.HasKey(t => t.Id);
        builder.Property(t => t.Id).ValueGeneratedNever();

        // Every transaction belongs to a wallet. Restrict: a wallet that has
        // history cannot be deleted and take its history with it.
        builder.HasOne<Wallet>()
            .WithMany()
            .HasForeignKey(t => t.WalletId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<Transfer>()
            .WithMany()
            .HasForeignKey(t => t.TransferId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Property(t => t.Type)
            .HasConversion<string>()
            .HasMaxLength(20);

        builder.Property(t => t.Amount).HasPrecision(18, 2);
        builder.Property(t => t.BalanceAfter).HasPrecision(18, 2);
        builder.Property(t => t.CreatedAtUtc).HasConversion<UtcDateTimeConverter>();

        // History is always read per wallet, newest first.
        builder.HasIndex(t => new { t.WalletId, t.CreatedAtUtc });
    }
}
