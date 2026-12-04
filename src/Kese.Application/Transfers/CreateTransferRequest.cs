using System.ComponentModel.DataAnnotations;

namespace Kese.Application.Transfers;

public sealed class CreateTransferRequest
{
    [Required]
    public Guid? FromWalletId { get; init; }

    [Required]
    public Guid? ToWalletId { get; init; }

    [Required]
    public decimal? Amount { get; init; }
}
