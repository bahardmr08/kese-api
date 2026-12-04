using System.ComponentModel.DataAnnotations;
using Kese.Api.Authentication;
using Kese.Application.Common;
using Kese.Application.Wallets;
using Microsoft.AspNetCore.Mvc;

namespace Kese.Api.Controllers;

// [ApiController] validates the request body automatically:
// a missing or invalid field returns 400 before our code runs.
// Every action needs a valid token (fallback policy) and works only on the
// signed-in user's own wallets; someone else's wallet is a 404.
[ApiController]
[Route("api/wallets")]
public sealed class WalletsController(WalletService walletService) : ControllerBase
{
    [HttpPost]
    [ProducesResponseType<WalletResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<WalletResponse>> Create(CreateWalletRequest request, CancellationToken cancellationToken)
    {
        var wallet = await walletService.CreateAsync(User.GetUserId(), request, cancellationToken);

        // 201 Created + a Location header that points at the new wallet.
        return CreatedAtAction(nameof(GetById), new { id = wallet.Id }, wallet);
    }

    [HttpGet("{id:guid}")]
    [ProducesResponseType<WalletResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<WalletResponse>> GetById(Guid id, CancellationToken cancellationToken)
    {
        var wallet = await walletService.GetAsync(User.GetUserId(), id, cancellationToken);
        return wallet is null ? NotFound() : Ok(wallet);
    }

    [HttpGet]
    [ProducesResponseType<IReadOnlyList<WalletResponse>>(StatusCodes.Status200OK)]
    public async Task<IReadOnlyList<WalletResponse>> List(CancellationToken cancellationToken) =>
        await walletService.ListAsync(User.GetUserId(), cancellationToken);

    [HttpPost("{id:guid}/deposit")]
    [ProducesResponseType<WalletTransactionResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<WalletTransactionResponse>> Deposit(
        Guid id,
        AmountRequest request,
        CancellationToken cancellationToken)
    {
        var transaction = await walletService.DepositAsync(User.GetUserId(), id, request, cancellationToken);
        return transaction is null ? NotFound() : Ok(transaction);
    }

    [HttpPost("{id:guid}/withdraw")]
    [ProducesResponseType<WalletTransactionResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<WalletTransactionResponse>> Withdraw(
        Guid id,
        AmountRequest request,
        CancellationToken cancellationToken)
    {
        var transaction = await walletService.WithdrawAsync(User.GetUserId(), id, request, cancellationToken);
        return transaction is null ? NotFound() : Ok(transaction);
    }

    [HttpGet("{id:guid}/transactions")]
    [ProducesResponseType<PagedResponse<WalletTransactionResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PagedResponse<WalletTransactionResponse>>> Transactions(
        Guid id,
        // Limits keep a single request small and stop (page - 1) * pageSize from overflowing.
        [FromQuery, Range(1, 1_000_000)] int page = 1,
        [FromQuery, Range(1, 100)] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        var history = await walletService.GetTransactionsAsync(User.GetUserId(), id, page, pageSize, cancellationToken);
        return history is null ? NotFound() : Ok(history);
    }
}
