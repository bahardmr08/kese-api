using Kese.Domain.Users;
using Kese.Domain.Wallets;
using Kese.Infrastructure.Persistence.Converters;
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

        // Every wallet belongs to a user. The foreign key also gives an index on UserId,
        // which "list my wallets" uses.
        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(w => w.UserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Property(w => w.OwnerName)
            .HasMaxLength(Wallet.OwnerNameMaxLength)
            .IsRequired();

        // Stored as text ("TRY"), not as a number: adding or reordering
        // enum members later cannot change what old rows mean.
        builder.Property(w => w.Currency)
            .HasConversion<string>()
            .HasMaxLength(3);

        builder.Property(w => w.Balance).HasPrecision(18, 2);

        // Every UPDATE becomes "... WHERE Id = @id AND Version = @versionWeRead".
        // If another request saved first, no row matches and EF throws
        // DbUpdateConcurrencyException instead of overwriting its balance.
        builder.Property(w => w.Version).IsConcurrencyToken();

        builder.Property(w => w.CreatedAtUtc).HasConversion<UtcDateTimeConverter>();
    }
}
