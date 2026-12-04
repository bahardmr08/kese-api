using Kese.Domain.Wallets;

namespace Kese.Application.Wallets;

// What the API returns. The entity itself never leaves the application layer.
public sealed record WalletResponse(
    Guid Id,
    string OwnerName,
    Currency Currency,
    decimal Balance,
    DateTime CreatedAtUtc)
{
    public static WalletResponse From(Wallet wallet) => new(
        wallet.Id,
        wallet.OwnerName,
        wallet.Currency,
        wallet.Balance,
        wallet.CreatedAtUtc);
}
