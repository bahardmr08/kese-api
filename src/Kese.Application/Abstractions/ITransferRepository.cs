using Kese.Domain.Transfers;

namespace Kese.Application.Abstractions;

public interface ITransferRepository
{
    void Add(Transfer transfer);
    /// <summary>The transfer only if this user sent or received it; otherwise null.</summary>
    Task<Transfer?> GetVisibleToUserAsync(Guid id, Guid userId, CancellationToken cancellationToken);

    /// <summary>Keys are unique per user: two users can use the same key independently.</summary>
    Task<Transfer?> GetByIdempotencyKeyAsync(Guid userId, string idempotencyKey, CancellationToken cancellationToken);
}
