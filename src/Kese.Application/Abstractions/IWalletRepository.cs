using Kese.Domain.Wallets;

namespace Kese.Application.Abstractions;

// The application layer only knows this interface.
// How wallets are stored (EF Core + SQLite today) lives in Infrastructure.
public interface IWalletRepository
{
    void Add(Wallet wallet);

    /// <summary>Any wallet, whoever owns it. Only for the receiving side of a transfer.</summary>
    Task<Wallet?> GetByIdAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>
    /// The wallet only if it belongs to this user. Someone else's wallet comes back
    /// as null, exactly like a wallet that does not exist.
    /// </summary>
    Task<Wallet?> GetOwnedAsync(Guid id, Guid userId, CancellationToken cancellationToken);

    Task<bool> IsOwnedAsync(Guid id, Guid userId, CancellationToken cancellationToken);
    Task<IReadOnlyList<Wallet>> ListByUserAsync(Guid userId, CancellationToken cancellationToken);
}
