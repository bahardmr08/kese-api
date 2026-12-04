using System.ComponentModel.DataAnnotations;
using Kese.Api.Authentication;
using Kese.Application.Transfers;
using Kese.Domain.Transfers;
using Microsoft.AspNetCore.Mvc;

namespace Kese.Api.Controllers;

[ApiController]
[Route("api/transfers")]
public sealed class TransfersController(TransferService transferService) : ControllerBase
{
    public const string IdempotencyKeyHeader = "Idempotency-Key";
    public const string ReplayedHeader = "Idempotent-Replayed";

    /// <summary>
    /// Moves money from one of the signed-in user's wallets to any wallet of the same currency.
    /// Send a new Idempotency-Key (for example a GUID) for every new transfer, and the
    /// same key when retrying: a retry returns the first result and moves no money.
    /// </summary>
    [HttpPost]
    [ProducesResponseType<TransferResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<TransferResponse>> Create(
        CreateTransferRequest request,
        [FromHeader(Name = IdempotencyKeyHeader)]
        [Required(ErrorMessage = "The Idempotency-Key header is required.")]
        [StringLength(Transfer.IdempotencyKeyMaxLength, MinimumLength = 1,
            ErrorMessage = "The Idempotency-Key header must be 1-64 characters.")]
        string? idempotencyKey,
        CancellationToken cancellationToken)
    {
        var result = await transferService.CreateAsync(User.GetUserId(), request, idempotencyKey!, cancellationToken);

        // Same answer as the first time, plus a header that says it is a replay.
        if (result.Replayed)
            Response.Headers[ReplayedHeader] = "true";

        return CreatedAtAction(nameof(GetById), new { id = result.Transfer.Id }, result.Transfer);
    }

    /// <summary>A transfer the signed-in user sent or received.</summary>
    [HttpGet("{id:guid}")]
    [ProducesResponseType<TransferResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<TransferResponse>> GetById(Guid id, CancellationToken cancellationToken)
    {
        var transfer = await transferService.GetAsync(User.GetUserId(), id, cancellationToken);
        return transfer is null ? NotFound() : Ok(transfer);
    }
}
