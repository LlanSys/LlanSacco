using LS.Api.Common.Authorization;
using LS.Api.Common.Controllers;
using LS.Application.Features.Banking.Settings.Commands;
using LS.Application.Features.Banking.Settings.Queries;
using LS.SharedKernel.Features.Banking.Settings.Dtos;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LS.Api.Features.Banking.Settings.Controllers;

[Authorize]
[Route("api/banking/settings")]
[RequireModule("banking")]
public class BankingSettingsController(IMediator mediator) : BaseController
{
    [HttpGet]
    [RequirePermission("dividends.view")]
    public async Task<IActionResult> Get(CancellationToken ct) => HandleResponse(await mediator.Send(new GetBankingSettingsQuery(), ct));

    [HttpPut]
    [RequirePermission("dividends.manage")]
    public async Task<IActionResult> Update(BankingSettingsDto settings, CancellationToken ct) =>
        HandleResponse(await mediator.Send(new UpdateBankingSettingsCommand(settings), ct));
}
