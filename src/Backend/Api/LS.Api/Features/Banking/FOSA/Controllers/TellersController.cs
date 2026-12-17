using LS.Api.Common.Authorization;
using LS.Api.Common.Controllers;
using System;
using System.Threading;
using System.Threading.Tasks;
using LS.Application.Features.Banking.FOSA.Commands;
using LS.Application.Features.Banking.FOSA.Queries;
using LS.SharedKernel.Dtos.Banking.FOSA;
using LS.SharedKernel.Dtos.Common;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LS.Api.Features.Banking.FOSA.Controllers;

[ApiController]
[Route("api/banking/fosa/tellers")]
[Authorize]
[RequireModule("banking")]
public class TellersController(IMediator mediator) : BaseController
{
    [HttpGet]
    [RequirePermission("banking-accounts.view")]
    public async Task<IActionResult> GetDesk(CancellationToken cancellationToken) =>
        HandleResponse(await mediator.Send(new GetTellerDeskQuery(), cancellationToken).ConfigureAwait(false));

    [HttpPost("tills")]
    [RequirePermission("teller-tills.manage")]
    public async Task<IActionResult> CreateTill(CreateTillRequest request, CancellationToken cancellationToken) =>
        HandleResponse(await mediator.Send(new CreateTillCommand(request), cancellationToken).ConfigureAwait(false));

    [HttpPost("vaults")]
    [RequirePermission("teller-tills.manage")]
    public async Task<IActionResult> CreateVault(CreateVaultRequest request, CancellationToken cancellationToken) =>
        HandleResponse(await mediator.Send(new CreateVaultCommand(request), cancellationToken).ConfigureAwait(false));

    [HttpPost("cash")]
    [RequirePermission("vault-transfers.create")]
    public async Task<IActionResult> MoveCash(MoveCashRequest request, CancellationToken cancellationToken) =>
        HandleResponse(await mediator.Send(new MoveCashCommand(request), cancellationToken).ConfigureAwait(false));

    [HttpPost("open")]
    [RequirePermission("teller-tills.manage")]
    public async Task<IActionResult> OpenTill([FromBody] OpenTillRequest request, CancellationToken cancellationToken)
    {
        var command = new OpenTillCommand(request.TellerTillId, request.TellerUserId);
        var response = await mediator.Send(command, cancellationToken).ConfigureAwait(false);
        return HandleResponse(response);
    }

    [HttpPost("close")]
    [RequirePermission("teller-tills.manage")]
    public async Task<IActionResult> CloseTill([FromBody] CloseTillRequest request, CancellationToken cancellationToken)
    {
        var breakdown = new LS.Domain.Features.Banking.FOSA.ValueObjects.DenominationBreakdown(
            request.Note1000Count,
            request.Note500Count,
            request.Note200Count,
            request.Note100Count,
            request.Note50Count,
            request.Coin20Count,
            request.Coin10Count,
            request.Coin5Count,
            request.Coin1Count);

        var command = new CloseTillCommand(request.TellerTillId, breakdown, request.Remarks);
        var response = await mediator.Send(command, cancellationToken).ConfigureAwait(false);
        return HandleResponse(response);
    }

    [HttpPost("vault-transfer")]
    [RequirePermission("vault-transfers.create")]
    public async Task<IActionResult> TransferToVault([FromBody] VaultTransferRequest request, CancellationToken cancellationToken)
    {
        var breakdown = new LS.Domain.Features.Banking.FOSA.ValueObjects.DenominationBreakdown(
            request.Note1000Count,
            request.Note500Count,
            request.Note200Count,
            request.Note100Count,
            request.Note50Count,
            request.Coin20Count,
            request.Coin10Count,
            request.Coin5Count,
            request.Coin1Count);

        var command = new VaultTransferCommand(request.TellerTillId, request.VaultId, breakdown, request.Remarks, request.RequestId);
        var response = await mediator.Send(command, cancellationToken).ConfigureAwait(false);
        return HandleResponse(response);
    }
}
