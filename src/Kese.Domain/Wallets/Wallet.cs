using Kese.Domain.Common;

namespace Kese.Domain.Wallets;

public class Wallet
{
    public const int OwnerNameMaxLength = 100;
    public const int MaxDecimalPlaces = 2;

    public Guid Id { get; private set; }

    // The user who owns this wallet. Only they can see it, move money out of it
    // or read its history; anyone can send money into it.
    public Guid UserId { get; private set; }

    public string OwnerName { get; private set; } = string.Empty;
    public Currency Currency { get; private set; }

    // Money is always decimal, never double: double cannot store 0.1 exactly.
    // The setter is private, so the balance can only change through the
    // methods below, which check the rules first.
    public decimal Balance { get; private set; }

    // Goes up by one on every balance change. The database only saves a wallet
    // if this number is still the one we read (optimistic concurrency), so two
    // requests that read the same balance cannot both write on top of it.
    public int Version { get; private set; }

    public DateTime CreatedAtUtc { get; private set; }

    // EF Core uses this constructor when it reads a wallet back from the database.
    private Wallet() { }

    public Wallet(Guid userId, string ownerName, Currency currency, DateTime createdAtUtc)
    {
        if (userId == Guid.Empty)
            throw new DomainException("A wallet must belong to a user.");

        if (string.IsNullOrWhiteSpace(ownerName))
            throw new DomainException("Owner name is required.");

        ownerName = ownerName.Trim();
        if (ownerName.Length > OwnerNameMaxLength)
            throw new DomainException($"Owner name must be at most {OwnerNameMaxLength} characters.");

        if (!Enum.IsDefined(currency))
            throw new DomainException($"Unknown currency: {currency}.");

        Id = Guid.NewGuid();
        UserId = userId;
        OwnerName = ownerName;
        Currency = currency;
        Balance = 0m;
        CreatedAtUtc = createdAtUtc;
    }

    public WalletTransaction Deposit(decimal amount, DateTime nowUtc) =>
        Credit(amount, TransactionType.Deposit, transferId: null, nowUtc);

    public WalletTransaction Withdraw(decimal amount, DateTime nowUtc) =>
        Debit(amount, TransactionType.Withdrawal, transferId: null, nowUtc);

    // Internal: only code inside the domain (Transfer) can move money with a transfer id.
    internal WalletTransaction Credit(decimal amount, TransactionType type, Guid? transferId, DateTime nowUtc)
    {
        EnsureValidAmount(amount);

        Balance += amount;
        Version++;
        return new WalletTransaction(Id, type, amount, Balance, transferId, nowUtc);
    }

    internal WalletTransaction Debit(decimal amount, TransactionType type, Guid? transferId, DateTime nowUtc)
    {
        EnsureValidAmount(amount);

        // Checked before anything changes: a failed debit leaves the balance untouched.
        if (amount > Balance)
            throw new DomainException("Insufficient balance.");

        Balance -= amount;
        Version++;
        return new WalletTransaction(Id, type, amount, Balance, transferId, nowUtc);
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
