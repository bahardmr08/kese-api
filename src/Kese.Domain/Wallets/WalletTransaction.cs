namespace Kese.Domain.Wallets;

/// <summary>
/// One line of a wallet's history. Every balance change creates one,
/// so the history always explains how the balance was reached.
/// </summary>
public class WalletTransaction
{
    public Guid Id { get; private set; }
    public Guid WalletId { get; private set; }
    public TransactionType Type { get; private set; }

    // Always positive; Type says which direction the money went.
    public decimal Amount { get; private set; }

    // The wallet balance right after this transaction.
    public decimal BalanceAfter { get; private set; }

    // Set for TransferOut / TransferIn lines: both sides of a transfer share it.
    public Guid? TransferId { get; private set; }

    public DateTime CreatedAtUtc { get; private set; }

    private WalletTransaction() { }

    // Internal: only Wallet can create a transaction, so a history line
    // can never exist without the balance change that goes with it.
    internal WalletTransaction(
        Guid walletId,
        TransactionType type,
        decimal amount,
        decimal balanceAfter,
        Guid? transferId,
        DateTime createdAtUtc)
    {
        Id = Guid.NewGuid();
        WalletId = walletId;
        Type = type;
        Amount = amount;
        BalanceAfter = balanceAfter;
        TransferId = transferId;
        CreatedAtUtc = createdAtUtc;
    }
}
