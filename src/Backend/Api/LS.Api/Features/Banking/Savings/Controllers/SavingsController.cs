using LS.Api.Common.Authorization;
using LS.Api.Common.Controllers;
using LS.Application.Features.Banking.Savings.Commands;
using LS.Application.Features.Banking.Savings.Queries;
using LS.SharedKernel.Features.Banking.Savings.Dtos;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace LS.Api.Features.Banking.Savings.Controllers;

[Authorize]
[Route("api/banking/savings")]
[ApiController]
[RequireModule("banking")]
public class SavingsController(IMediator mediator) : BaseController
{
    [HttpGet("members/{memberId}")]
    [RequirePermission("banking-accounts.view")]
    public async Task<IActionResult> GetMemberAccounts(Guid memberId)
    {
        var response = await mediator.Send(new GetMemberSavingsAccountsQuery(memberId)).ConfigureAwait(false);
        return HandleResponse(response);
    }

    [HttpPost("deposit")]
    [RequirePermission("banking-transactions.post")]
    public async Task<IActionResult> Deposit(DepositSavingsRequest request)
    {
        var response = await mediator.Send(new DepositSavingsCommand(request)).ConfigureAwait(false);
        return HandleResponse(response);
    }

    [HttpPost("withdraw")]
    [RequirePermission("banking-transactions.post")]
    public async Task<IActionResult> Withdraw(WithdrawSavingsRequest request)
    {
        var response = await mediator.Send(new WithdrawSavingsCommand(request)).ConfigureAwait(false);
        return HandleResponse(response);
    }

    /// <summary>Pays out the whole balance and closes the account.</summary>
    [HttpPost("accounts/{accountId:guid}/close")]
    [RequirePermission("banking-transactions.post")]
    public async Task<IActionResult> Close(Guid accountId, CloseSavingsAccountRequest request, CancellationToken ct) =>
        HandleResponse(await mediator.Send(new CloseSavingsAccountCommand(accountId, request), ct));
}
