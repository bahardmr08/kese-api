using Kese.Application.Abstractions;
using Kese.Domain.Transfers;
using Microsoft.EntityFrameworkCore;

namespace Kese.Infrastructure.Persistence;

public sealed class TransferRepository(KeseDbContext db) : ITransferRepository
{
    public void Add(Transfer transfer) => db.Transfers.Add(transfer);

    // Visible to the sender, and to the owner of the receiving wallet.
    public Task<Transfer?> GetVisibleToUserAsync(Guid id, Guid userId, CancellationToken cancellationToken) =>
        db.Transfers
            .AsNoTracking()
            .Where(t => t.Id == id)
            .Where(t => t.UserId == userId
                || db.Wallets.Any(w => w.Id == t.ToWalletId && w.UserId == userId))
            .FirstOrDefaultAsync(cancellationToken);

    public Task<Transfer?> GetByIdempotencyKeyAsync(
        Guid userId,
        string idempotencyKey,
        CancellationToken cancellationToken) =>
        db.Transfers
            .AsNoTracking()
            .FirstOrDefaultAsync(t => t.UserId == userId && t.IdempotencyKey == idempotencyKey, cancellationToken);
}
