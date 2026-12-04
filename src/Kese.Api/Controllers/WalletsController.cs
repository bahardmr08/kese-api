using Kese.Application.Wallets;
using Microsoft.AspNetCore.Mvc;

namespace Kese.Api.Controllers;

// [ApiController] validates the request body automatically:
// a missing or invalid field returns 400 before our code runs.
[ApiController]
[Route("api/wallets")]
public sealed class WalletsController(WalletService walletService) : ControllerBase
{
    [HttpPost]
    [ProducesResponseType<WalletResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<WalletResponse>> Create(CreateWalletRequest request, CancellationToken cancellationToken)
    {
        var wallet = await walletService.CreateAsync(request, cancellationToken);

        // 201 Created + a Location header that points at the new wallet.
        return CreatedAtAction(nameof(GetById), new { id = wallet.Id }, wallet);
    }

    [HttpGet("{id:guid}")]
    [ProducesResponseType<WalletResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<WalletResponse>> GetById(Guid id, CancellationToken cancellationToken)
    {
        var wallet = await walletService.GetAsync(id, cancellationToken);
        return wallet is null ? NotFound() : Ok(wallet);
    }

    [HttpGet]
    [ProducesResponseType<IReadOnlyList<WalletResponse>>(StatusCodes.Status200OK)]
    public async Task<IReadOnlyList<WalletResponse>> List(CancellationToken cancellationToken) =>
        await walletService.ListAsync(cancellationToken);
}
