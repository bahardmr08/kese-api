using Kese.Domain.Wallets;

namespace Kese.Application.Abstractions;

// The application layer only knows this interface.
// How wallets are stored (EF Core + SQLite today) lives in Infrastructure.
public interface IWalletRepository
{
    void Add(Wallet wallet);
    Task<Wallet?> GetByIdAsync(Guid id, CancellationToken cancellationToken);
    Task<bool> ExistsAsync(Guid id, CancellationToken cancellationToken);
    Task<IReadOnlyList<Wallet>> ListAsync(CancellationToken cancellationToken);
}
