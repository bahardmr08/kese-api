using Kese.Application.Abstractions;
using Kese.Domain.Wallets;
using Microsoft.EntityFrameworkCore;

namespace Kese.Infrastructure.Persistence;

public sealed class WalletTransactionRepository(KeseDbContext db) : IWalletTransactionRepository
{
    public void Add(WalletTransaction transaction) => db.WalletTransactions.Add(transaction);

    public Task<int> CountByWalletAsync(Guid walletId, CancellationToken cancellationToken) =>
        db.WalletTransactions.CountAsync(t => t.WalletId == walletId, cancellationToken);

    public async Task<IReadOnlyList<WalletTransaction>> ListByWalletAsync(
        Guid walletId,
        int skip,
        int take,
        CancellationToken cancellationToken) =>
        await db.WalletTransactions
            .AsNoTracking()
            .Where(t => t.WalletId == walletId)
            .OrderByDescending(t => t.CreatedAtUtc)
            .ThenByDescending(t => t.Id) // unique tie-breaker, so pages never overlap
            .Skip(skip)
            .Take(take)
            .ToListAsync(cancellationToken);
}
