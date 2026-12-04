namespace Kese.Application.Abstractions;

// Saves every change made in one request together, in a single database transaction.
// This matters for transfers: both wallets are updated, or neither is.
public interface IUnitOfWork
{
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
