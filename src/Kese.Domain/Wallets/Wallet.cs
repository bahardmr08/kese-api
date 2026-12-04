using Kese.Domain.Common;

namespace Kese.Domain.Wallets;

public class Wallet
{
    public const int OwnerNameMaxLength = 100;

    public Guid Id { get; private set; }
    public string OwnerName { get; private set; } = string.Empty;
    public Currency Currency { get; private set; }

    // Money is always decimal, never double: double cannot store 0.1 exactly.
    // The setter is private, so the balance can only change through methods
    // of this class that check the rules (deposit/withdraw come next).
    public decimal Balance { get; private set; }

    public DateTime CreatedAtUtc { get; private set; }

    // EF Core uses this constructor when it reads a wallet back from the database.
    private Wallet() { }

    public Wallet(string ownerName, Currency currency, DateTime createdAtUtc)
    {
        if (string.IsNullOrWhiteSpace(ownerName))
            throw new DomainException("Owner name is required.");

        ownerName = ownerName.Trim();
        if (ownerName.Length > OwnerNameMaxLength)
            throw new DomainException($"Owner name must be at most {OwnerNameMaxLength} characters.");

        if (!Enum.IsDefined(currency))
            throw new DomainException($"Unknown currency: {currency}.");

        Id = Guid.NewGuid();
        OwnerName = ownerName;
        Currency = currency;
        Balance = 0m;
        CreatedAtUtc = createdAtUtc;
    }
}
