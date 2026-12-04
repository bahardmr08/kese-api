using Kese.Application.Abstractions;
using Kese.Domain.Common;
using Kese.Domain.Wallets;

namespace Kese.Application.Wallets;

public sealed class WalletService(
    IWalletRepository wallets,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider)
{
    public async Task<WalletResponse> CreateAsync(CreateWalletRequest request, CancellationToken cancellationToken)
    {
        var currency = request.Currency ?? throw new DomainException("Currency is required.");

        // TimeProvider instead of DateTime.UtcNow, so tests can control the clock.
        var now = timeProvider.GetUtcNow().UtcDateTime;
        var wallet = new Wallet(request.OwnerName ?? string.Empty, currency, now);

        wallets.Add(wallet);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return WalletResponse.From(wallet);
    }

    public async Task<WalletResponse?> GetAsync(Guid id, CancellationToken cancellationToken)
    {
        var wallet = await wallets.GetByIdAsync(id, cancellationToken);
        return wallet is null ? null : WalletResponse.From(wallet);
    }

    public async Task<IReadOnlyList<WalletResponse>> ListAsync(CancellationToken cancellationToken)
    {
        var list = await wallets.ListAsync(cancellationToken);
        return list.Select(WalletResponse.From).ToList();
    }
}
