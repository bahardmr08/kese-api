using Kese.Domain.Common;
using Kese.Domain.Transfers;
using Kese.Domain.Wallets;

namespace Kese.UnitTests.Transfers;

public class TransferTests
{
    private static readonly DateTime Now = new(2026, 12, 5, 10, 0, 0, DateTimeKind.Utc);
    private const string Key = "key-1";

    private static Wallet WalletWith(decimal balance, Currency currency = Currency.TRY)
    {
        var wallet = new Wallet(Guid.NewGuid(), "Owner", currency, Now);
        if (balance > 0)
            wallet.Deposit(balance, Now);
        return wallet;
    }

    [Fact]
    public void Transfer_moves_money_and_records_both_sides()
    {
        var from = WalletWith(100m);
        var to = WalletWith(20m);

        var result = Transfer.Execute(from, to, 30.25m, Key, Now);

        Assert.Equal(69.75m, from.Balance);
        Assert.Equal(50.25m, to.Balance);

        Assert.Equal(from.Id, result.Transfer.FromWalletId);
        Assert.Equal(to.Id, result.Transfer.ToWalletId);
        Assert.Equal(30.25m, result.Transfer.Amount);
        Assert.Equal(Currency.TRY, result.Transfer.Currency);
        Assert.Equal(Key, result.Transfer.IdempotencyKey);

        Assert.Equal(TransactionType.TransferOut, result.Debit.Type);
        Assert.Equal(from.Id, result.Debit.WalletId);
        Assert.Equal(69.75m, result.Debit.BalanceAfter);

        Assert.Equal(TransactionType.TransferIn, result.Credit.Type);
        Assert.Equal(to.Id, result.Credit.WalletId);
        Assert.Equal(50.25m, result.Credit.BalanceAfter);

        // Both history lines point at the same transfer.
        Assert.Equal(result.Transfer.Id, result.Debit.TransferId);
        Assert.Equal(result.Transfer.Id, result.Credit.TransferId);
    }

    [Fact]
    public void Money_is_neither_created_nor_lost()
    {
        var from = WalletWith(100m);
        var to = WalletWith(0m);
        var totalBefore = from.Balance + to.Balance;

        Transfer.Execute(from, to, 42.42m, Key, Now);

        Assert.Equal(totalBefore, from.Balance + to.Balance);
    }

    [Fact]
    public void Insufficient_balance_is_rejected_and_no_wallet_changes()
    {
        var from = WalletWith(10m);
        var to = WalletWith(5m);

        var error = Assert.Throws<DomainException>(() => Transfer.Execute(from, to, 10.01m, Key, Now));

        Assert.Equal("Insufficient balance.", error.Message);
        Assert.Equal(10m, from.Balance);
        Assert.Equal(5m, to.Balance);
    }

    [Fact]
    public void Transfer_to_the_same_wallet_is_rejected()
    {
        var wallet = WalletWith(100m);

        Assert.Throws<DomainException>(() => Transfer.Execute(wallet, wallet, 10m, Key, Now));
        Assert.Equal(100m, wallet.Balance);
    }

    [Fact]
    public void Wallets_with_different_currencies_are_rejected()
    {
        var from = WalletWith(100m, Currency.TRY);
        var to = WalletWith(0m, Currency.USD);

        Assert.Throws<DomainException>(() => Transfer.Execute(from, to, 10m, Key, Now));
        Assert.Equal(100m, from.Balance);
        Assert.Equal(0m, to.Balance);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Blank_idempotency_key_is_rejected(string key)
    {
        var from = WalletWith(100m);
        var to = WalletWith(0m);

        Assert.Throws<DomainException>(() => Transfer.Execute(from, to, 10m, key, Now));
        Assert.Equal(100m, from.Balance);
    }

    [Fact]
    public void Idempotency_key_longer_than_the_limit_is_rejected()
    {
        var from = WalletWith(100m);
        var to = WalletWith(0m);
        var tooLong = new string('k', Transfer.IdempotencyKeyMaxLength + 1);

        Assert.Throws<DomainException>(() => Transfer.Execute(from, to, 10m, tooLong, Now));
    }

    [Fact]
    public void Invalid_amount_is_rejected_and_no_wallet_changes()
    {
        var from = WalletWith(100m);
        var to = WalletWith(0m);

        Assert.Throws<DomainException>(() => Transfer.Execute(from, to, 0m, Key, Now));
        Assert.Throws<DomainException>(() => Transfer.Execute(from, to, 1.005m, Key, Now));
        Assert.Equal(100m, from.Balance);
        Assert.Equal(0m, to.Balance);
    }

    [Fact]
    public void Transfer_belongs_to_the_owner_of_the_source_wallet()
    {
        var from = WalletWith(100m);
        var to = WalletWith(0m);

        var transfer = Transfer.Execute(from, to, 10m, Key, Now).Transfer;

        // Idempotency keys are scoped by this id, so it must be the sender's.
        Assert.Equal(from.UserId, transfer.UserId);
        Assert.NotEqual(to.UserId, transfer.UserId);
    }

    [Fact]
    public void Matches_compares_wallets_and_amount()
    {
        var from = WalletWith(100m);
        var to = WalletWith(0m);
        var transfer = Transfer.Execute(from, to, 10m, Key, Now).Transfer;

        Assert.True(transfer.Matches(from.Id, to.Id, 10.00m));
        Assert.False(transfer.Matches(from.Id, to.Id, 11m));
        Assert.False(transfer.Matches(to.Id, from.Id, 10m));
    }
}
