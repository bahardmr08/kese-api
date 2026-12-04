using System.ComponentModel.DataAnnotations;

namespace Kese.Application.Wallets;

public sealed class AmountRequest
{
    // Nullable for the same reason as Currency: a missing amount must be
    // a 400 error, not a silent 0.
    [Required]
    public decimal? Amount { get; init; }
}
