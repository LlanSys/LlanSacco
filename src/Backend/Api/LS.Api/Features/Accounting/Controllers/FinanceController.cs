using Asp.Versioning;
using LS.Api.Common.Authorization;
using LS.Api.Common.Controllers;
using LS.Application.Features.Accounting.Commands;
using LS.Application.Features.Accounting.Queries;
using LS.Application.Features.Accounting.Queries.GetIntegrationErrors;
using LS.Application.Features.Accounting.Queries.GetLedgerAccountMappings;
using LS.SharedKernel.Features.Accounting.Dtos;
using LS.SharedKernel.Dtos.Common;
using MediatR;
using Microsoft.AspNetCore.Mvc;
using System;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;

namespace LS.Api.Features.Accounting.Controllers;

/// <summary>
/// Handles financial reporting endpoints.
/// </summary>
[Route("api/v{version:apiVersion}/finance")]
[ApiVersion("1.0")]
[ApiController]
[RequireModule("accounting")]
public class FinanceController(ISender sender) : BaseController
{
    /// <summary>
    /// Gets the trial balance as of a specified date.
    /// </summary>
    /// <param name="asOfDate">The last day to include (optional, defaults to today in Kenya).</param>
    /// <returns>The trial balance.</returns>
    [HttpGet("trial-balance")]
    [RequirePermission("transactions.view")]
    [ProducesResponseType(typeof(AppResponse<TrialBalanceResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetTrialBalance([FromQuery] DateOnly? asOfDate)
    {
        var query = new GetTrialBalanceQuery(asOfDate);
        var result = await sender.Send(query).ConfigureAwait(false);
        return HandleResponse(result);
    }

    /// <summary>
    /// Compares the ledger with the records behind it, such as customer balances.
    /// </summary>
    [HttpGet("balance-check")]
    [RequirePermission("transactions.view")]
    [ProducesResponseType(typeof(AppResponse<BalanceCheckResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetBalanceCheck()
    {
        var result = await sender.Send(new GetBalanceCheckQuery()).ConfigureAwait(false);
        return HandleResponse(result);
    }

    /// <summary>
    /// Gets which financial years are locked or can be.
    /// </summary>
    [HttpGet("financial-years")]
    [RequirePermission("transactions.view")]
    [ProducesResponseType(typeof(AppResponse<FinancialYearsResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetFinancialYears()
    {
        var result = await sender.Send(new GetFinancialYearsQuery()).ConfigureAwait(false);
        return HandleResponse(result);
    }

    /// <summary>
    /// Locks a finished financial year, so nothing more can be posted in it.
    /// </summary>
    [HttpPost("financial-years/lock")]
    [RequirePermission("financial-years.close")]
    [ProducesResponseType(typeof(AppResponse<bool>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(AppResponse<bool>), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> LockFinancialYear([FromBody] FinancialYearLockRequest request)
    {
        var result = await sender.Send(new LockFinancialYearCommand(request)).ConfigureAwait(false);
        return HandleResponse(result);
    }

    /// <summary>
    /// Reopens the most recent locked financial year.
    /// </summary>
    [HttpPost("financial-years/reopen")]
    [RequirePermission("financial-years.close")]
    [ProducesResponseType(typeof(AppResponse<bool>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(AppResponse<bool>), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> ReopenFinancialYear([FromBody] FinancialYearLockRequest request)
    {
        var result = await sender.Send(new ReopenFinancialYearCommand(request)).ConfigureAwait(false);
        return HandleResponse(result);
    }

    /// <summary>
    /// Gets the dashboard statistics for the accounting module.
    /// </summary>
    [HttpGet("dashboard-stats")]
    [RequirePermission("transactions.view")]
    [ProducesResponseType(typeof(AppResponse<AccountingDashboardStatsResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetDashboardStats()
    {
        var result = await sender.Send(new GetAccountingDashboardStatsQuery()).ConfigureAwait(false);
        return HandleResponse(result);
    }

    /// <summary>
    /// Gets the income statement for a specified date range.
    /// </summary>
    /// <param name="startDate">The first day to include (optional, defaults to the start of this year).</param>
    /// <param name="endDate">The last day to include (optional, defaults to today in Kenya).</param>
    /// <returns>The income statement.</returns>
    [HttpGet("income-statement")]
    [RequirePermission("transactions.view")]
    [ProducesResponseType(typeof(AppResponse<IncomeStatementResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetIncomeStatement([FromQuery] DateOnly? startDate, [FromQuery] DateOnly? endDate)
    {
        var query = new GetIncomeStatementQuery(startDate, endDate);
        var result = await sender.Send(query).ConfigureAwait(false);
        return HandleResponse(result);
    }

    /// <summary>
    /// Gets the balance sheet as of a specified date.
    /// </summary>
    /// <param name="asOfDate">The last day to include (optional, defaults to today in Kenya).</param>
    /// <returns>The balance sheet.</returns>
    [HttpGet("balance-sheet")]
    [RequirePermission("transactions.view")]
    [ProducesResponseType(typeof(AppResponse<BalanceSheetResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetBalanceSheet([FromQuery] DateOnly? asOfDate)
    {
        var query = new GetBalanceSheetQuery(asOfDate);
        var result = await sender.Send(query).ConfigureAwait(false);
        return HandleResponse(result);
    }

    /// <summary>
    /// Gets the chart of accounts.
    /// </summary>
    /// <returns>A list of accounts.</returns>
    [HttpGet("accounts")]
    [RequirePermission("transactions.view")]
    [ProducesResponseType(typeof(AppResponse<System.Collections.Generic.IReadOnlyList<AccountResponse>>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAccounts()
    {
        var query = new GetAccountsQuery();
        var result = await sender.Send(query).ConfigureAwait(false);
        return HandleResponse(result);
    }

    /// <summary>
    /// Submits a journal entry for approval. It is posted only when another user approves it.
    /// </summary>
    /// <param name="request">The journal entry details.</param>
    /// <returns>The ID of the journal awaiting approval.</returns>
    [HttpPost("journals")]
    [RequirePermission("transactions.create")]
    [ProducesResponseType(typeof(AppResponse<Guid>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(AppResponse<Guid>), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> PostJournal([FromBody] CreateJournalRequest request)
    {
        var command = new CreateJournalCommand(request);
        var result = await sender.Send(command).ConfigureAwait(false);
        return HandleResponse(result);
    }

    /// <summary>
    /// Gets the journals the signed-in user submitted for approval, newest first, with where each stands.
    /// </summary>
    [HttpGet("journals/mine")]
    [RequirePermission("transactions.create", "transactions.reverse")]
    [ProducesResponseType(typeof(AppResponse<System.Collections.Generic.IReadOnlyList<SubmittedJournalResponse>>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetMySubmittedJournals()
    {
        var result = await sender.Send(new GetMySubmittedJournalsQuery()).ConfigureAwait(false);
        return HandleResponse(result);
    }

    /// <summary>
    /// Gets the active branches a journal line can be booked to.
    /// </summary>
    [HttpGet("journal-branches")]
    [RequirePermission("transactions.create")]
    [ProducesResponseType(typeof(AppResponse<System.Collections.Generic.IReadOnlyList<LS.SharedKernel.Features.Shared.Branches.Dtos.BranchResponse>>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetJournalBranches()
    {
        var result = await sender.Send(new GetJournalBranchesQuery()).ConfigureAwait(false);
        return HandleResponse(result);
    }

    /// <summary>
    /// Gets the journals awaiting approval, oldest first.
    /// </summary>
    [HttpGet("journals/pending")]
    [RequirePermission("transactions.approve", "transactions.approve.senior")]
    [ProducesResponseType(typeof(AppResponse<System.Collections.Generic.IReadOnlyList<PendingJournalResponse>>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetPendingJournals()
    {
        var result = await sender.Send(new GetPendingJournalsQuery()).ConfigureAwait(false);
        return HandleResponse(result);
    }

    /// <summary>
    /// Approves a journal, and posts it once it has every approval its amount needs. The preparer and all approvers are
    /// different people.
    /// </summary>
    [HttpPost("journals/{id:guid}/approve")]
    [RequirePermission("transactions.approve", "transactions.approve.senior")]
    [ProducesResponseType(typeof(AppResponse<JournalApprovalProgressResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(AppResponse<JournalApprovalProgressResponse>), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(AppResponse<JournalApprovalProgressResponse>), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> ApproveJournal(Guid id)
    {
        var result = await sender.Send(new ApproveJournalCommand(id)).ConfigureAwait(false);
        return HandleResponse(result);
    }

    /// <summary>
    /// Rejects a journal awaiting approval, with a reason. The reviewer must not be the person who prepared it.
    /// </summary>
    [HttpPost("journals/{id:guid}/reject")]
    [RequirePermission("transactions.approve", "transactions.approve.senior")]
    [ProducesResponseType(typeof(AppResponse<bool>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(AppResponse<bool>), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(AppResponse<bool>), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> RejectJournal(Guid id, [FromBody] RejectJournalRequest request)
    {
        var result = await sender.Send(new RejectJournalCommand(id, request.Reason)).ConfigureAwait(false);
        return HandleResponse(result);
    }

    /// <summary>
    /// Gets the journal approval policy with its history, the personal ceilings and who can approve journals.
    /// </summary>
    [HttpGet("journal-approval-policy")]
    [RequirePermission("journal-approval-policy.manage")]
    [ProducesResponseType(typeof(AppResponse<JournalApprovalPolicyResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetJournalApprovalPolicy()
    {
        var result = await sender.Send(new GetJournalApprovalPolicyQuery()).ConfigureAwait(false);
        return HandleResponse(result);
    }

    /// <summary>
    /// Saves a new version of the journal approval policy. It applies to journals submitted from then on.
    /// </summary>
    /// <returns>The new version's number.</returns>
    [HttpPost("journal-approval-policy")]
    [RequirePermission("journal-approval-policy.manage")]
    [ProducesResponseType(typeof(AppResponse<int>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(AppResponse<int>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(AppResponse<int>), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> SaveJournalApprovalPolicy([FromBody] SaveJournalApprovalPolicyRequest request)
    {
        var result = await sender.Send(new SaveJournalApprovalPolicyCommand(request)).ConfigureAwait(false);
        return HandleResponse(result);
    }

    /// <summary>
    /// Lets a standard approver count as senior for journals up to an amount. Nobody can grant this to themselves.
    /// </summary>
    /// <returns>The ID of the ceiling.</returns>
    [HttpPost("approver-ceilings")]
    [RequirePermission("journal-approval-policy.manage")]
    [ProducesResponseType(typeof(AppResponse<Guid>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(AppResponse<Guid>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(AppResponse<Guid>), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(AppResponse<Guid>), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(AppResponse<Guid>), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> GrantApproverCeiling([FromBody] GrantApproverCeilingRequest request)
    {
        var result = await sender.Send(new GrantApproverCeilingCommand(request)).ConfigureAwait(false);
        return HandleResponse(result);
    }

    /// <summary>
    /// Ends a personal ceiling. Approvals already given under it stand.
    /// </summary>
    [HttpPost("approver-ceilings/{id:guid}/revoke")]
    [RequirePermission("journal-approval-policy.manage")]
    [ProducesResponseType(typeof(AppResponse<bool>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(AppResponse<bool>), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(AppResponse<bool>), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> RevokeApproverCeiling(Guid id)
    {
        var result = await sender.Send(new RevokeApproverCeilingCommand(id)).ConfigureAwait(false);
        return HandleResponse(result);
    }

    /// <summary>
    /// Withdraws a journal awaiting approval, with a reason. Only the person who prepared it can withdraw it.
    /// </summary>
    [HttpPost("journals/{id:guid}/withdraw")]
    [RequirePermission("transactions.create", "transactions.reverse")]
    [ProducesResponseType(typeof(AppResponse<bool>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(AppResponse<bool>), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(AppResponse<bool>), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> WithdrawJournal(Guid id, [FromBody] WithdrawJournalRequest request)
    {
        var result = await sender.Send(new WithdrawJournalCommand(id, request.Reason)).ConfigureAwait(false);
        return HandleResponse(result);
    }

    /// <summary>
    /// Submits a reversal of a posted journal that staff entered. It is posted only when another user approves it.
    /// </summary>
    /// <returns>The ID of the reversal awaiting approval.</returns>
    [HttpPost("journals/{id:guid}/reverse")]
    [RequirePermission("transactions.reverse")]
    [ProducesResponseType(typeof(AppResponse<Guid>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(AppResponse<Guid>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(AppResponse<Guid>), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(AppResponse<Guid>), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(AppResponse<Guid>), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> ReverseJournal(Guid id, [FromBody] ReverseJournalRequest request)
    {
        var result = await sender.Send(new ReverseJournalCommand(id, request)).ConfigureAwait(false);
        return HandleResponse(result);
    }

    /// <summary>
    /// Gets one page of the posted journals, newest first.
    /// </summary>
    [HttpGet("journals")]
    [RequirePermission("transactions.view")]
    [ProducesResponseType(typeof(AppResponse<PagedResponse<JournalRegisterResponse, Guid>>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(AppResponse<PagedResponse<JournalRegisterResponse, Guid>>), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> GetJournalRegister([FromQuery] JournalRegisterRequest request)
    {
        var result = await sender.Send(new GetJournalRegisterQuery(request)).ConfigureAwait(false);
        return HandleResponse(result);
    }

    /// <summary>
    /// Gets every branch, closed ones included, to filter posted journals by.
    /// </summary>
    [HttpGet("journals/branches")]
    [RequirePermission("transactions.view")]
    [ProducesResponseType(typeof(AppResponse<System.Collections.Generic.IReadOnlyList<LS.SharedKernel.Features.Shared.Branches.Dtos.BranchResponse>>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetRegisterBranches()
    {
        var result = await sender.Send(new GetRegisterBranchesQuery()).ConfigureAwait(false);
        return HandleResponse(result);
    }

    /// <summary>
    /// Gets the list of integration errors (DLQ) for accounting events.
    /// </summary>
    /// <param name="status">Optional status filter (e.g., PendingRetry, Resolved).</param>
    /// <returns>A list of accounting integration errors.</returns>
    [HttpGet("integration-errors")]
    [RequirePermission("accounting-integrations.view")]
    [ProducesResponseType(typeof(AppResponse<System.Collections.Generic.IEnumerable<AccountingIntegrationErrorResponse>>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetIntegrationErrors([FromQuery] string? status = null)
    {
        var query = new GetIntegrationErrorsQuery(status);
        var result = await sender.Send(query).ConfigureAwait(false);
        return HandleResponse(result);
    }

    /// <summary>
    /// Retries a failed integration event from the DLQ.
    /// </summary>
    /// <param name="id">The ID of the integration error.</param>
    /// <returns>Success or failure of the retry operation.</returns>
    [HttpPost("integration-errors/{id}/retry")]
    [RequirePermission("accounting-integrations.retry")]
    [ProducesResponseType(typeof(AppResponse<bool>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(AppResponse<bool>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(AppResponse<bool>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> RetryIntegrationError([FromRoute] Guid id)
    {
        var command = new RetryIntegrationEventCommand(id);
        var result = await sender.Send(command).ConfigureAwait(false);
        return HandleResponse(result);
    }

    /// <summary>
    /// Lists the ledger accounts mapped to products and the tenant's default payment channel.
    /// </summary>
    [HttpGet("ledger-account-mappings")]
    [RequirePermission("gl-mappings.view")]
    [ProducesResponseType(typeof(AppResponse<System.Collections.Generic.IReadOnlyList<LedgerAccountMappingResponse>>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetLedgerAccountMappings()
    {
        var result = await sender.Send(new GetLedgerAccountMappingsQuery()).ConfigureAwait(false);
        return HandleResponse(result);
    }

    /// <summary>
    /// Lists what ledger accounts can be mapped to, such as each product.
    /// </summary>
    [HttpGet("ledger-subjects")]
    [RequirePermission("gl-mappings.view")]
    [ProducesResponseType(typeof(AppResponse<System.Collections.Generic.IReadOnlyList<LedgerSubjectResponse>>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetLedgerSubjects()
    {
        var result = await sender.Send(new GetLedgerSubjectsQuery()).ConfigureAwait(false);
        return HandleResponse(result);
    }

    /// <summary>
    /// Creates or updates the ledger accounts for a product or the default payment channel.
    /// </summary>
    /// <param name="request">The subject, its identity and the control and interest accounts.</param>
    [HttpPut("ledger-account-mappings")]
    [RequirePermission("gl-mappings.manage")]
    [ProducesResponseType(typeof(AppResponse<Guid>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(AppResponse<Guid>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(AppResponse<Guid>), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(AppResponse<Guid>), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> UpsertLedgerAccountMapping([FromBody] UpsertLedgerAccountMappingRequest request)
    {
        var result = await sender.Send(new UpsertLedgerAccountMappingCommand(request)).ConfigureAwait(false);
        return HandleResponse(result);
    }

}
