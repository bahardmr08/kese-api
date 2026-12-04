using System.ComponentModel.DataAnnotations;
using Kese.Domain.Wallets;

namespace Kese.Application.Wallets;

public sealed class CreateWalletRequest
{
    [Required]
    [StringLength(Wallet.OwnerNameMaxLength)]
    public string? OwnerName { get; init; }

    // Nullable on purpose: if the client forgets this field, a plain enum would
    // silently become its first value (TRY). Nullable + [Required] returns 400 instead.
    [Required]
    public Currency? Currency { get; init; }
}
