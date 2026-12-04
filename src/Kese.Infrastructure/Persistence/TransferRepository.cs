using Kese.Application.Abstractions;
using Kese.Domain.Transfers;
using Microsoft.EntityFrameworkCore;

namespace Kese.Infrastructure.Persistence;

public sealed class TransferRepository(KeseDbContext db) : ITransferRepository
{
    public void Add(Transfer transfer) => db.Transfers.Add(transfer);

    public Task<Transfer?> GetByIdAsync(Guid id, CancellationToken cancellationToken) =>
        db.Transfers.AsNoTracking().FirstOrDefaultAsync(t => t.Id == id, cancellationToken);

    public Task<Transfer?> GetByIdempotencyKeyAsync(string idempotencyKey, CancellationToken cancellationToken) =>
        db.Transfers.AsNoTracking().FirstOrDefaultAsync(t => t.IdempotencyKey == idempotencyKey, cancellationToken);
}
