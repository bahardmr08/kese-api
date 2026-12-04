using Kese.Domain.Common;
using Kese.Domain.Wallets;

namespace Kese.UnitTests.Wallets;

public class WalletTests
{
    private static readonly DateTime Now = new(2026, 12, 4, 12, 0, 0, DateTimeKind.Utc);
    private static readonly Guid UserId = Guid.NewGuid();

    public static TheoryData<decimal> NonPositiveAmounts => new() { 0m, -1m, -0.01m };

    private static Wallet NewWallet() => new(UserId, "Bahar Demir", Currency.TRY, Now);

    // --- Creating a wallet ---

    [Fact]
    public void New_wallet_starts_with_zero_balance()
    {
        var wallet = NewWallet();

        Assert.Equal(0m, wallet.Balance);
        Assert.Equal(Currency.TRY, wallet.Currency);
        Assert.NotEqual(Guid.Empty, wallet.Id);
        Assert.Equal(UserId, wallet.UserId);
    }

    [Fact]
    public void Wallet_without_an_owner_is_rejected()
    {
        Assert.Throws<DomainException>(() => new Wallet(Guid.Empty, "Bahar Demir", Currency.TRY, Now));
    }

    [Fact]
    public void Owner_name_is_trimmed()
    {
        var wallet = new Wallet(UserId, "  Bahar Demir  ", Currency.USD, Now);

        Assert.Equal("Bahar Demir", wallet.OwnerName);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Blank_owner_name_is_rejected(string ownerName)
    {
        Assert.Throws<DomainException>(() => new Wallet(UserId, ownerName, Currency.TRY, Now));
    }

    [Fact]
    public void Owner_name_longer_than_the_limit_is_rejected()
    {
        var tooLong = new string('a', Wallet.OwnerNameMaxLength + 1);

        Assert.Throws<DomainException>(() => new Wallet(UserId, tooLong, Currency.TRY, Now));
    }

    [Fact]
    public void Unknown_currency_is_rejected()
    {
        Assert.Throws<DomainException>(() => new Wallet(UserId, "Bahar", (Currency)99, Now));
    }

    // --- Deposit ---

    [Fact]
    public void Deposit_increases_the_balance_and_records_a_transaction()
    {
        var wallet = NewWallet();

        var transaction = wallet.Deposit(150.75m, Now);

        Assert.Equal(150.75m, wallet.Balance);
        Assert.Equal(wallet.Id, transaction.WalletId);
        Assert.Equal(TransactionType.Deposit, transaction.Type);
        Assert.Equal(150.75m, transaction.Amount);
        Assert.Equal(150.75m, transaction.BalanceAfter);
        Assert.Equal(Now, transaction.CreatedAtUtc);
    }

    [Theory]
    [MemberData(nameof(NonPositiveAmounts))]
    public void Deposit_of_zero_or_negative_amount_is_rejected(decimal amount)
    {
        var wallet = NewWallet();

        Assert.Throws<DomainException>(() => wallet.Deposit(amount, Now));
        Assert.Equal(0m, wallet.Balance);
    }

    [Fact]
    public void Deposit_with_more_than_two_decimal_places_is_rejected()
    {
        var wallet = NewWallet();

        Assert.Throws<DomainException>(() => wallet.Deposit(10.005m, Now));
        Assert.Equal(0m, wallet.Balance);
    }

    [Fact]
    public void Decimal_keeps_money_exact()
    {
        // With double, 0.1 + 0.2 is 0.30000000000000004. With decimal it is exactly 0.3.
        var wallet = NewWallet();

        wallet.Deposit(0.1m, Now);
        wallet.Deposit(0.2m, Now);

        Assert.Equal(0.3m, wallet.Balance);
    }

    // --- Withdraw ---

    [Fact]
    public void Withdraw_decreases_the_balance_and_records_a_transaction()
    {
        var wallet = NewWallet();
        wallet.Deposit(100m, Now);

        var transaction = wallet.Withdraw(30.50m, Now);

        Assert.Equal(69.50m, wallet.Balance);
        Assert.Equal(TransactionType.Withdrawal, transaction.Type);
        Assert.Equal(30.50m, transaction.Amount);
        Assert.Equal(69.50m, transaction.BalanceAfter);
    }

    [Fact]
    public void Withdrawing_the_whole_balance_leaves_zero()
    {
        var wallet = NewWallet();
        wallet.Deposit(100m, Now);

        wallet.Withdraw(100m, Now);

        Assert.Equal(0m, wallet.Balance);
    }

    [Fact]
    public void Withdrawing_more_than_the_balance_is_rejected_and_balance_is_unchanged()
    {
        var wallet = NewWallet();
        wallet.Deposit(100m, Now);

        var error = Assert.Throws<DomainException>(() => wallet.Withdraw(100.01m, Now));

        Assert.Equal("Insufficient balance.", error.Message);
        Assert.Equal(100m, wallet.Balance);
    }

    [Theory]
    [MemberData(nameof(NonPositiveAmounts))]
    public void Withdraw_of_zero_or_negative_amount_is_rejected(decimal amount)
    {
        var wallet = NewWallet();
        wallet.Deposit(100m, Now);

        Assert.Throws<DomainException>(() => wallet.Withdraw(amount, Now));
        Assert.Equal(100m, wallet.Balance);
    }

    [Fact]
    public void Version_goes_up_on_every_balance_change_only()
    {
        var wallet = NewWallet();
        Assert.Equal(0, wallet.Version);

        wallet.Deposit(100m, Now);
        wallet.Withdraw(10m, Now);
        Assert.Equal(2, wallet.Version);

        // A rejected withdrawal changes nothing, not even the version.
        Assert.Throws<DomainException>(() => wallet.Withdraw(1000m, Now));
        Assert.Equal(2, wallet.Version);
    }

    [Fact]
    public void Balance_after_follows_every_step()
    {
        var wallet = NewWallet();

        var first = wallet.Deposit(200m, Now);
        var second = wallet.Withdraw(50m, Now);
        var third = wallet.Deposit(25.25m, Now);

        Assert.Equal(200m, first.BalanceAfter);
        Assert.Equal(150m, second.BalanceAfter);
        Assert.Equal(175.25m, third.BalanceAfter);
        Assert.Equal(175.25m, wallet.Balance);
    }
}
