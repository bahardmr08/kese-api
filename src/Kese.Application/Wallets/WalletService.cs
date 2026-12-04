using Kese.Application.Abstractions;
using Kese.Application.Common;
using Kese.Domain.Common;
using Kese.Domain.Wallets;

namespace Kese.Application.Wallets;

public sealed class WalletService(
    IWalletRepository wallets,
    IWalletTransactionRepository transactions,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider)
{
    // Every method takes the id of the signed-in user (from the access token).
    // A wallet that belongs to someone else is treated exactly like one that does
    // not exist: the caller gets 404, not 403, so it cannot even learn that it exists.

    public async Task<WalletResponse> CreateAsync(
        Guid userId,
        CreateWalletRequest request,
        CancellationToken cancellationToken)
    {
        var currency = request.Currency ?? throw new DomainException("Currency is required.");

        var wallet = new Wallet(userId, request.OwnerName ?? string.Empty, currency, UtcNow());

        wallets.Add(wallet);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return WalletResponse.From(wallet);
    }

    public async Task<WalletResponse?> GetAsync(Guid userId, Guid id, CancellationToken cancellationToken)
    {
        var wallet = await wallets.GetOwnedAsync(id, userId, cancellationToken);
        return wallet is null ? null : WalletResponse.From(wallet);
    }

    public async Task<IReadOnlyList<WalletResponse>> ListAsync(Guid userId, CancellationToken cancellationToken)
    {
        var list = await wallets.ListByUserAsync(userId, cancellationToken);
        return list.Select(WalletResponse.From).ToList();
    }

    /// <returns>The new transaction, or null if the user has no such wallet.</returns>
    public async Task<WalletTransactionResponse?> DepositAsync(
        Guid userId,
        Guid walletId,
        AmountRequest request,
        CancellationToken cancellationToken)
    {
        var amount = request.Amount ?? throw new DomainException("Amount is required.");

        var wallet = await wallets.GetOwnedAsync(walletId, userId, cancellationToken);
        if (wallet is null)
            return null;

        var transaction = wallet.Deposit(amount, UtcNow());
        transactions.Add(transaction);

        // One SaveChanges = one database transaction: the new balance and
        // the history line are written together, or not at all.
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return WalletTransactionResponse.From(transaction);
    }

    /// <returns>The new transaction, or null if the user has no such wallet.</returns>
    public async Task<WalletTransactionResponse?> WithdrawAsync(
        Guid userId,
        Guid walletId,
        AmountRequest request,
        CancellationToken cancellationToken)
    {
        var amount = request.Amount ?? throw new DomainException("Amount is required.");

        var wallet = await wallets.GetOwnedAsync(walletId, userId, cancellationToken);
        if (wallet is null)
            return null;

        var transaction = wallet.Withdraw(amount, UtcNow());
        transactions.Add(transaction);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return WalletTransactionResponse.From(transaction);
    }

    /// <returns>One page of history, newest first, or null if the user has no such wallet.</returns>
    public async Task<PagedResponse<WalletTransactionResponse>?> GetTransactionsAsync(
        Guid userId,
        Guid walletId,
        int page,
        int pageSize,
        CancellationToken cancellationToken)
    {
        if (!await wallets.IsOwnedAsync(walletId, userId, cancellationToken))
            return null;

        var totalCount = await transactions.CountByWalletAsync(walletId, cancellationToken);
        var items = await transactions.ListByWalletAsync(
            walletId,
            skip: (page - 1) * pageSize,
            take: pageSize,
            cancellationToken);

        return new PagedResponse<WalletTransactionResponse>(
            items.Select(WalletTransactionResponse.From).ToList(),
            page,
            pageSize,
            totalCount);
    }

    // TimeProvider instead of DateTime.UtcNow, so tests can control the clock.
    private DateTime UtcNow() => timeProvider.GetUtcNow().UtcDateTime;
}
