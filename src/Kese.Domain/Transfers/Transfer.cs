using Kese.Domain.Common;
using Kese.Domain.Wallets;

namespace Kese.Domain.Transfers;

/// <summary>
/// Money moved from one wallet to another. Created only through <see cref="Execute"/>,
/// which also produces the two history lines (one per wallet).
/// </summary>
public class Transfer
{
    public const int IdempotencyKeyMaxLength = 64;

    public Guid Id { get; private set; }

    // The user who sent the money (the owner of the source wallet).
    // Idempotency keys are unique per user, not across all users.
    public Guid UserId { get; private set; }

    public Guid FromWalletId { get; private set; }
    public Guid ToWalletId { get; private set; }
    public decimal Amount { get; private set; }
    public Currency Currency { get; private set; }

    // The key the client sent with the request. The database keeps (UserId, key)
    // unique, so the same request can never create a second transfer.
    public string IdempotencyKey { get; private set; } = string.Empty;

    public DateTime CreatedAtUtc { get; private set; }

    private Transfer() { }

    public static TransferResult Execute(
        Wallet from,
        Wallet to,
        decimal amount,
        string idempotencyKey,
        DateTime nowUtc)
    {
        if (from.Id == to.Id)
            throw new DomainException("Cannot transfer to the same wallet.");

        if (from.Currency != to.Currency)
            throw new DomainException("Both wallets must have the same currency.");

        if (string.IsNullOrWhiteSpace(idempotencyKey) || idempotencyKey.Length > IdempotencyKeyMaxLength)
            throw new DomainException($"Idempotency key must be 1-{IdempotencyKeyMaxLength} characters.");

        var transfer = new Transfer
        {
            Id = Guid.NewGuid(),
            UserId = from.UserId,
            FromWalletId = from.Id,
            ToWalletId = to.Id,
            Amount = amount,
            Currency = from.Currency,
            IdempotencyKey = idempotencyKey,
            CreatedAtUtc = nowUtc
        };

        // Debit first: it checks the amount and the balance. If it throws,
        // nothing has changed on either wallet.
        var debit = from.Debit(amount, TransactionType.TransferOut, transfer.Id, nowUtc);
        var credit = to.Credit(amount, TransactionType.TransferIn, transfer.Id, nowUtc);

        return new TransferResult(transfer, debit, credit);
    }

    /// <summary>True if a retried request asks for exactly this transfer.</summary>
    public bool Matches(Guid fromWalletId, Guid toWalletId, decimal amount) =>
        FromWalletId == fromWalletId && ToWalletId == toWalletId && Amount == amount;
}

public sealed record TransferResult(Transfer Transfer, WalletTransaction Debit, WalletTransaction Credit);
