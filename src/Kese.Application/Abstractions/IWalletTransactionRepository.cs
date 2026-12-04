using Kese.Domain.Wallets;

namespace Kese.Application.Abstractions;

public interface IWalletTransactionRepository
{
    void Add(WalletTransaction transaction);
    Task<int> CountByWalletAsync(Guid walletId, CancellationToken cancellationToken);

    // Newest first.
    Task<IReadOnlyList<WalletTransaction>> ListByWalletAsync(
        Guid walletId,
        int skip,
        int take,
        CancellationToken cancellationToken);
}
