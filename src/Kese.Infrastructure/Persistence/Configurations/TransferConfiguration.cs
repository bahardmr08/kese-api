using Kese.Domain.Transfers;
using Kese.Domain.Users;
using Kese.Domain.Wallets;
using Kese.Infrastructure.Persistence.Converters;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Kese.Infrastructure.Persistence.Configurations;

public sealed class TransferConfiguration : IEntityTypeConfiguration<Transfer>
{
    public void Configure(EntityTypeBuilder<Transfer> builder)
    {
        builder.ToTable("Transfers");
        builder.HasKey(t => t.Id);
        builder.Property(t => t.Id).ValueGeneratedNever();

        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(t => t.UserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<Wallet>()
            .WithMany()
            .HasForeignKey(t => t.FromWalletId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<Wallet>()
            .WithMany()
            .HasForeignKey(t => t.ToWalletId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Property(t => t.Amount).HasPrecision(18, 2);

        builder.Property(t => t.Currency)
            .HasConversion<string>()
            .HasMaxLength(3);

        builder.Property(t => t.IdempotencyKey)
            .HasMaxLength(Transfer.IdempotencyKeyMaxLength)
            .IsRequired();

        // The real guarantee behind idempotency. The service checks for the key first,
        // but two identical requests can pass that check at the same moment;
        // the database then accepts only one of them.
        // Per user: one user's key must not block or replay another user's transfer.
        builder.HasIndex(t => new { t.UserId, t.IdempotencyKey }).IsUnique();

        builder.Property(t => t.CreatedAtUtc).HasConversion<UtcDateTimeConverter>();
    }
}
