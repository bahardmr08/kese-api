using Kese.Domain.Wallets;

namespace Kese.Application.Wallets;

public sealed record WalletTransactionResponse(
    Guid Id,
    Guid WalletId,
    TransactionType Type,
    decimal Amount,
    decimal BalanceAfter,
    Guid? TransferId,
    DateTime CreatedAtUtc)
{
    public static WalletTransactionResponse From(WalletTransaction transaction) => new(
        transaction.Id,
        transaction.WalletId,
        transaction.Type,
        transaction.Amount,
        transaction.BalanceAfter,
        transaction.TransferId,
        transaction.CreatedAtUtc);
}
