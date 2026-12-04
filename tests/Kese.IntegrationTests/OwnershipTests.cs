using Kese.Application.Common;
using Kese.Application.Transfers;
using Kese.Application.Wallets;

namespace Kese.IntegrationTests;

// Every user sees and spends only their own wallets.
// Someone else's wallet behaves exactly like a wallet that does not exist.
public sealed class OwnershipTests : IDisposable
{
    private readonly TestDatabase _database = new();

    [Fact]
    public async Task Another_users_wallet_cannot_be_read_or_changed()
    {
        var alice = await _database.CreateWalletAsync(100m);
        var mallory = await _database.CreateUserAsync();

        await using var db = _database.CreateContext();
        var wallets = TestDatabase.WalletService(db);
        var amount = new AmountRequest { Amount = 10m };

        Assert.Null(await wallets.GetAsync(mallory, alice.Id, CancellationToken.None));
        Assert.Null(await wallets.DepositAsync(mallory, alice.Id, amount, CancellationToken.None));
        Assert.Null(await wallets.WithdrawAsync(mallory, alice.Id, amount, CancellationToken.None));
        Assert.Null(await wallets.GetTransactionsAsync(mallory, alice.Id, 1, 20, CancellationToken.None));

        Assert.Equal(100m, await _database.BalanceOfAsync(alice.Id));

        // The owner still can.
        Assert.NotNull(await wallets.GetAsync(alice.UserId, alice.Id, CancellationToken.None));
    }

    [Fact]
    public async Task The_list_contains_only_the_users_own_wallets()
    {
        var first = await _database.CreateWalletAsync(0m);
        var second = await _database.CreateWalletAsync(0m, first.UserId);
        await _database.CreateWalletAsync(0m); // someone else's

        await using var db = _database.CreateContext();
        var list = await TestDatabase.WalletService(db).ListAsync(first.UserId, CancellationToken.None);

        // Same items, in any order, and nothing else.
        Assert.Equivalent(new[] { first.Id, second.Id }, list.Select(w => w.Id).ToArray(), strict: true);
    }

    [Fact]
    public async Task Money_cannot_be_sent_from_another_users_wallet()
    {
        var alice = await _database.CreateWalletAsync(100m);
        var mallory = await _database.CreateWalletAsync(0m);

        await using var db = _database.CreateContext();
        var request = new CreateTransferRequest { FromWalletId = alice.Id, ToWalletId = mallory.Id, Amount = 50m };

        await Assert.ThrowsAsync<NotFoundException>(() => TestDatabase.TransferService(db)
            .CreateAsync(mallory.UserId, request, "key-1", CancellationToken.None));

        Assert.Equal(100m, await _database.BalanceOfAsync(alice.Id));
        Assert.Equal(0m, await _database.BalanceOfAsync(mallory.Id));
    }

    [Fact]
    public async Task A_transfer_is_visible_to_its_sender_and_receiver_only()
    {
        var sender = await _database.CreateWalletAsync(100m);
        var receiver = await _database.CreateWalletAsync(0m);
        var stranger = await _database.CreateUserAsync();

        await using var db = _database.CreateContext();
        var transfers = TestDatabase.TransferService(db);
        var created = await transfers.CreateAsync(
            sender.UserId,
            new CreateTransferRequest { FromWalletId = sender.Id, ToWalletId = receiver.Id, Amount = 10m },
            "key-1",
            CancellationToken.None);
        var id = created.Transfer.Id;

        Assert.NotNull(await transfers.GetAsync(sender.UserId, id, CancellationToken.None));
        Assert.NotNull(await transfers.GetAsync(receiver.UserId, id, CancellationToken.None));
        Assert.Null(await transfers.GetAsync(stranger, id, CancellationToken.None));
    }

    public void Dispose() => _database.Dispose();
}
