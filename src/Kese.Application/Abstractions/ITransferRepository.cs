using Kese.Domain.Transfers;

namespace Kese.Application.Abstractions;

public interface ITransferRepository
{
    void Add(Transfer transfer);
    Task<Transfer?> GetByIdAsync(Guid id, CancellationToken cancellationToken);
    Task<Transfer?> GetByIdempotencyKeyAsync(string idempotencyKey, CancellationToken cancellationToken);
}
