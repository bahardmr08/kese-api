using Kese.Application.Abstractions;
using Kese.Application.Common;
using Kese.Domain.Common;
using Kese.Domain.Transfers;

namespace Kese.Application.Transfers;

public sealed class TransferService(
    IWalletRepository wallets,
    ITransferRepository transfers,
    IWalletTransactionRepository transactions,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider)
{
    public async Task<CreateTransferResult> CreateAsync(
        Guid userId,
        CreateTransferRequest request,
        string idempotencyKey,
        CancellationToken cancellationToken)
    {
        var fromId = request.FromWalletId ?? throw new DomainException("FromWalletId is required.");
        var toId = request.ToWalletId ?? throw new DomainException("ToWalletId is required.");
        var amount = request.Amount ?? throw new DomainException("Amount is required.");

        // 1) Has this user sent this key before? Then this is a retry: return the first
        //    result, do not move the money again. Keys are looked up per user, so another
        //    user's key can never replay (or block) this user's transfer.
        var existing = await transfers.GetByIdempotencyKeyAsync(userId, idempotencyKey, cancellationToken);
        if (existing is not null)
        {
            if (!existing.Matches(fromId, toId, amount))
                throw new IdempotencyKeyMismatchException(
                    "This Idempotency-Key was already used for a different transfer.");

            return new CreateTransferResult(TransferResponse.From(existing), Replayed: true);
        }

        // 2) New request: load both wallets and let the domain move the money.
        //    Money can only leave the user's own wallet; it can go to anyone's.
        var from = await wallets.GetOwnedAsync(fromId, userId, cancellationToken)
            ?? throw new NotFoundException("Source wallet not found.");
        var to = await wallets.GetByIdAsync(toId, cancellationToken)
            ?? throw new NotFoundException("Target wallet not found.");

        var result = Transfer.Execute(from, to, amount, idempotencyKey, timeProvider.GetUtcNow().UtcDateTime);

        transfers.Add(result.Transfer);
        transactions.Add(result.Debit);
        transactions.Add(result.Credit);

        // 3) One SaveChanges = one database transaction: both balances, both history
        //    lines and the transfer are written together, or not at all.
        //    If another request changed one of the wallets meanwhile (Version check),
        //    or used the same key at the same moment (unique index), this throws
        //    ConflictException and nothing is saved.
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return new CreateTransferResult(TransferResponse.From(result.Transfer), Replayed: false);
    }

    /// <returns>The transfer if this user sent or received it; otherwise null.</returns>
    public async Task<TransferResponse?> GetAsync(Guid userId, Guid id, CancellationToken cancellationToken)
    {
        var transfer = await transfers.GetVisibleToUserAsync(id, userId, cancellationToken);
        return transfer is null ? null : TransferResponse.From(transfer);
    }
}
