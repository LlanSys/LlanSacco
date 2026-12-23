using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.Accounting.Dtos;
using System;
using System.Threading.Tasks;

namespace LS.UI.Blazor.Features.Accounting.Contracts.Interfaces;

internal interface IFinanceService
{
    Task<AppResponse<TrialBalanceResponse>> GetTrialBalanceAsync(DateOnly? asOfDate);
    Task<AppResponse<IncomeStatementResponse>> GetIncomeStatementAsync(DateOnly? startDate, DateOnly? endDate);
    Task<AppResponse<BalanceSheetResponse>> GetBalanceSheetAsync(DateOnly? asOfDate);
    Task<AppResponse<BalanceCheckResponse>> GetBalanceCheckAsync();
    Task<AppResponse<FinancialYearsResponse>> GetFinancialYearsAsync();
    Task<AppResponse<bool>> LockFinancialYearAsync(FinancialYearLockRequest request);
    Task<AppResponse<bool>> ReopenFinancialYearAsync(FinancialYearLockRequest request);
    Task<AppResponse<AccountingDashboardStatsResponse>> GetDashboardStatsAsync();
    Task<AppResponse<System.Collections.Generic.IReadOnlyList<AccountResponse>>> GetAccountsAsync();
    /// <summary>Submits a journal; it is posted only once it has every approval its amount needs.</summary>
    Task<AppResponse<Guid>> SubmitJournalAsync(CreateJournalRequest request);
    Task<AppResponse<System.Collections.Generic.IReadOnlyList<PendingJournalResponse>>> GetPendingJournalsAsync();
    Task<AppResponse<System.Collections.Generic.IReadOnlyList<SubmittedJournalResponse>>> GetMySubmittedJournalsAsync();
    Task<AppResponse<System.Collections.Generic.IReadOnlyList<LS.SharedKernel.Features.Shared.Branches.Dtos.BranchResponse>>> GetJournalBranchesAsync();
    Task<AppResponse<JournalApprovalProgressResponse>> ApproveJournalAsync(Guid journalId);
    Task<AppResponse<JournalApprovalPolicyResponse>> GetJournalApprovalPolicyAsync();
    Task<AppResponse<int>> SaveJournalApprovalPolicyAsync(SaveJournalApprovalPolicyRequest request);
    Task<AppResponse<Guid>> GrantApproverCeilingAsync(GrantApproverCeilingRequest request);
    Task<AppResponse<bool>> RevokeApproverCeilingAsync(Guid ceilingId);
    Task<AppResponse<bool>> RejectJournalAsync(Guid journalId, RejectJournalRequest request);
    Task<AppResponse<bool>> WithdrawJournalAsync(Guid journalId, WithdrawJournalRequest request);

    /// <summary>Submits a reversal; it is posted only once it has every approval its amount needs.</summary>
    Task<AppResponse<Guid>> ReverseJournalAsync(Guid journalId, ReverseJournalRequest request);

    /// <summary>One page of the posted journals, newest first.</summary>
    Task<AppResponse<PagedResponse<JournalRegisterResponse, Guid>>> GetJournalRegisterAsync(JournalRegisterRequest request);

    /// <summary>Every branch, closed ones included.</summary>
    Task<AppResponse<System.Collections.Generic.IReadOnlyList<LS.SharedKernel.Features.Shared.Branches.Dtos.BranchResponse>>> GetRegisterBranchesAsync();
    Task<AppResponse<System.Collections.Generic.IEnumerable<AccountingIntegrationErrorResponse>>> GetIntegrationErrorsAsync(string? status = null);
    Task<AppResponse<bool>> RetryIntegrationEventAsync(Guid errorId);
    Task<AppResponse<System.Collections.Generic.IReadOnlyList<LedgerAccountMappingResponse>>> GetLedgerAccountMappingsAsync();
    Task<AppResponse<System.Collections.Generic.IReadOnlyList<LedgerSubjectResponse>>> GetLedgerSubjectsAsync();
    Task<AppResponse<Guid>> UpsertLedgerAccountMappingAsync(UpsertLedgerAccountMappingRequest request);
}
