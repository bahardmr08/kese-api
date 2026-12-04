using Kese.Application.Abstractions;
using Kese.Domain.Wallets;
using Microsoft.EntityFrameworkCore;

namespace Kese.Infrastructure.Persistence;

public sealed class WalletRepository(KeseDbContext db) : IWalletRepository
{
    public void Add(Wallet wallet) => db.Wallets.Add(wallet);

    public Task<Wallet?> GetByIdAsync(Guid id, CancellationToken cancellationToken) =>
        db.Wallets.FirstOrDefaultAsync(w => w.Id == id, cancellationToken);

    public Task<bool> ExistsAsync(Guid id, CancellationToken cancellationToken) =>
        db.Wallets.AnyAsync(w => w.Id == id, cancellationToken);

    public async Task<IReadOnlyList<Wallet>> ListAsync(CancellationToken cancellationToken) =>
        await db.Wallets
            .AsNoTracking() // read-only list: EF does not need to watch these for changes
            .OrderBy(w => w.CreatedAtUtc)
            .ToListAsync(cancellationToken);
}
