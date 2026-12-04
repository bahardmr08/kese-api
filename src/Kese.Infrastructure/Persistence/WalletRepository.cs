using Kese.Application.Abstractions;
using Kese.Domain.Wallets;
using Microsoft.EntityFrameworkCore;

namespace Kese.Infrastructure.Persistence;

public sealed class WalletRepository(KeseDbContext db) : IWalletRepository
{
    public void Add(Wallet wallet) => db.Wallets.Add(wallet);

    public Task<Wallet?> GetByIdAsync(Guid id, CancellationToken cancellationToken) =>
        db.Wallets.FirstOrDefaultAsync(w => w.Id == id, cancellationToken);

    // The owner check is part of the query (WHERE Id = @id AND UserId = @userId),
    // so someone else's wallet is never even loaded.
    public Task<Wallet?> GetOwnedAsync(Guid id, Guid userId, CancellationToken cancellationToken) =>
        db.Wallets.FirstOrDefaultAsync(w => w.Id == id && w.UserId == userId, cancellationToken);

    public Task<bool> IsOwnedAsync(Guid id, Guid userId, CancellationToken cancellationToken) =>
        db.Wallets.AnyAsync(w => w.Id == id && w.UserId == userId, cancellationToken);

    public async Task<IReadOnlyList<Wallet>> ListByUserAsync(Guid userId, CancellationToken cancellationToken) =>
        await db.Wallets
            .AsNoTracking() // read-only list: EF does not need to watch these for changes
            .Where(w => w.UserId == userId)
            .OrderBy(w => w.CreatedAtUtc)
            .ToListAsync(cancellationToken);
}
