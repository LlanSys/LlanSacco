using LS.Api.Common.Authorization;
using LS.Api.Common.Controllers;
using LS.Application.Features.Banking.Ledger.Commands;
using LS.Application.Features.Banking.Ledger.Queries;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LS.Api.Features.Banking.Ledger.Controllers;

/// <summary>Member transactions made before they posted to the ledger.</summary>
[Authorize]
[Route("api/banking/past-transactions")]
[RequireModule("banking")]
public class PastTransactionsController(IMediator mediator) : BaseController
{
    [HttpGet]
    [RequirePermission("accounting-integrations.view")]
    public async Task<IActionResult> Get(DateTimeOffset from, CancellationToken ct) =>
        HandleResponse(await mediator.Send(new GetPastTransactionsQuery(from.ToUniversalTime()), ct));

    [HttpPost]
    [RequirePermission("accounting-integrations.retry")]
    public async Task<IActionResult> Post(DateTimeOffset from, CancellationToken ct) =>
        HandleResponse(await mediator.Send(new PostPastTransactionsCommand(from.ToUniversalTime()), ct));
}
