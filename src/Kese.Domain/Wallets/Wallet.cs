using Kese.Domain.Common;

namespace Kese.Domain.Wallets;

public class Wallet
{
    public const int OwnerNameMaxLength = 100;
    public const int MaxDecimalPlaces = 2;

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

    public WalletTransaction Deposit(decimal amount, DateTime nowUtc)
    {
        EnsureValidAmount(amount);

        Balance += amount;
        return new WalletTransaction(Id, TransactionType.Deposit, amount, Balance, nowUtc);
    }

    public WalletTransaction Withdraw(decimal amount, DateTime nowUtc)
    {
        EnsureValidAmount(amount);

        // Checked before anything changes: a failed withdrawal leaves the balance untouched.
        if (amount > Balance)
            throw new DomainException("Insufficient balance.");

        Balance -= amount;
        return new WalletTransaction(Id, TransactionType.Withdrawal, amount, Balance, nowUtc);
    }

    private static void EnsureValidAmount(decimal amount)
    {
        if (amount <= 0)
            throw new DomainException("Amount must be greater than zero.");

        // 10.005 is not a real amount of money: kuruş has two digits.
        if (decimal.Round(amount, MaxDecimalPlaces) != amount)
            throw new DomainException($"Amount can have at most {MaxDecimalPlaces} decimal places.");
    }
}
