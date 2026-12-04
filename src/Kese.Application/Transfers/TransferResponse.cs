using Kese.Domain.Transfers;
using Kese.Domain.Wallets;

namespace Kese.Application.Transfers;

public sealed record TransferResponse(
    Guid Id,
    Guid FromWalletId,
    Guid ToWalletId,
    decimal Amount,
    Currency Currency,
    DateTime CreatedAtUtc)
{
    public static TransferResponse From(Transfer transfer) => new(
        transfer.Id,
        transfer.FromWalletId,
        transfer.ToWalletId,
        transfer.Amount,
        transfer.Currency,
        transfer.CreatedAtUtc);
}

/// <param name="Replayed">
/// True when the Idempotency-Key was seen before and the stored transfer is
/// returned instead of moving money again.
/// </param>
public sealed record CreateTransferResult(TransferResponse Transfer, bool Replayed);
