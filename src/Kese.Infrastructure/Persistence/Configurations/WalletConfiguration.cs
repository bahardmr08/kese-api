using Kese.Domain.Wallets;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Kese.Infrastructure.Persistence.Configurations;

public sealed class WalletConfiguration : IEntityTypeConfiguration<Wallet>
{
    public void Configure(EntityTypeBuilder<Wallet> builder)
    {
        builder.ToTable("Wallets");
        builder.HasKey(w => w.Id);
        builder.Property(w => w.Id).ValueGeneratedNever();

        builder.Property(w => w.OwnerName)
            .HasMaxLength(Wallet.OwnerNameMaxLength)
            .IsRequired();

        // Stored as text ("TRY"), not as a number: adding or reordering
        // enum members later cannot change what old rows mean.
        builder.Property(w => w.Currency)
            .HasConversion<string>()
            .HasMaxLength(3);

        builder.Property(w => w.Balance).HasPrecision(18, 2);

        // SQLite has no date type and forgets that the value was UTC.
        // Mark it as UTC again when reading, so the API returns "...Z".
        builder.Property(w => w.CreatedAtUtc)
            .HasConversion(v => v, v => DateTime.SpecifyKind(v, DateTimeKind.Utc));
    }
}
