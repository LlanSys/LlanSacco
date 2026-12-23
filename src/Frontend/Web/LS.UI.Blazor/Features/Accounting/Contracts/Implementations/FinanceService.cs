using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.Accounting.Dtos;
using LS.UI.Blazor.Features.Accounting.Contracts.Interfaces;
using LS.UI.Blazor.Features.Shared.BackendApi.Contracts.Interfaces;
using LS.UI.Blazor.Configuration;
using Microsoft.Extensions.Options;
using System;
using System.Net.Http;
using System.Threading.Tasks;

namespace LS.UI.Blazor.Features.Accounting.Contracts.Implementations;

internal sealed class FinanceService(IBackendApiClient apiClient, IOptions<BackendApiSettings> apiSettings) : IFinanceService
{
    public Task<AppResponse<TrialBalanceResponse>> GetTrialBalanceAsync(DateOnly? asOfDate)
    {
        var url = "api/v1.0/finance/trial-balance";

        if (asOfDate.HasValue)
        {
            url += $"?asOfDate={asOfDate.Value:yyyy-MM-dd}";
        }

        return apiClient.SendAsync<TrialBalanceResponse>(
            HttpMethod.Get,
            url
        );
    }

    public Task<AppResponse<BalanceCheckResponse>> GetBalanceCheckAsync() =>
        apiClient.SendAsync<BalanceCheckResponse>(HttpMethod.Get, "api/v1.0/finance/balance-check");

    public Task<AppResponse<FinancialYearsResponse>> GetFinancialYearsAsync() =>
        apiClient.SendAsync<FinancialYearsResponse>(HttpMethod.Get, "api/v1.0/finance/financial-years");

    public Task<AppResponse<bool>> LockFinancialYearAsync(FinancialYearLockRequest request) =>
        apiClient.SendAsync<bool>(HttpMethod.Post, "api/v1.0/finance/financial-years/lock", request);

    public Task<AppResponse<bool>> ReopenFinancialYearAsync(FinancialYearLockRequest request) =>
        apiClient.SendAsync<bool>(HttpMethod.Post, "api/v1.0/finance/financial-years/reopen", request);

    public Task<AppResponse<IncomeStatementResponse>> GetIncomeStatementAsync(DateOnly? startDate, DateOnly? endDate)
    {
        var url = "api/v1.0/finance/income-statement";

        var queryParams = new System.Collections.Generic.List<string>();

        if (startDate.HasValue)
        {
            queryParams.Add($"startDate={startDate.Value:yyyy-MM-dd}");
        }

        if (endDate.HasValue)
        {
            queryParams.Add($"endDate={endDate.Value:yyyy-MM-dd}");
        }

        if (queryParams.Count > 0)
        {
            url += "?" + string.Join("&", queryParams);
        }

        return apiClient.SendAsync<IncomeStatementResponse>(
            HttpMethod.Get,
            url
        );
    }

    public Task<AppResponse<BalanceSheetResponse>> GetBalanceSheetAsync(DateOnly? asOfDate)
    {
        var url = "api/v1.0/finance/balance-sheet";

        if (asOfDate.HasValue)
        {
            url += $"?asOfDate={asOfDate.Value:yyyy-MM-dd}";
        }

        return apiClient.SendAsync<BalanceSheetResponse>(
            HttpMethod.Get,
            url
        );
    }

    public Task<AppResponse<AccountingDashboardStatsResponse>> GetDashboardStatsAsync()
    {
        return apiClient.SendAsync<AccountingDashboardStatsResponse>(
            HttpMethod.Get,
            "api/v1.0/finance/dashboard-stats"
        );
    }

    public Task<AppResponse<System.Collections.Generic.IReadOnlyList<AccountResponse>>> GetAccountsAsync()
    {
        var url = "api/v1.0/finance/accounts";
        return apiClient.SendAsync<System.Collections.Generic.IReadOnlyList<AccountResponse>>(
            HttpMethod.Get,
            url
        );
    }

    public Task<AppResponse<Guid>> SubmitJournalAsync(CreateJournalRequest request) =>
        apiClient.SendAsync<Guid>(HttpMethod.Post, "api/v1.0/finance/journals", request);

    public Task<AppResponse<System.Collections.Generic.IReadOnlyList<PendingJournalResponse>>> GetPendingJournalsAsync() =>
        apiClient.SendAsync<System.Collections.Generic.IReadOnlyList<PendingJournalResponse>>(
            HttpMethod.Get,
            "api/v1.0/finance/journals/pending");

    public Task<AppResponse<System.Collections.Generic.IReadOnlyList<SubmittedJournalResponse>>> GetMySubmittedJournalsAsync() =>
        apiClient.SendAsync<System.Collections.Generic.IReadOnlyList<SubmittedJournalResponse>>(
            HttpMethod.Get,
            "api/v1.0/finance/journals/mine");

    public Task<AppResponse<System.Collections.Generic.IReadOnlyList<LS.SharedKernel.Features.Shared.Branches.Dtos.BranchResponse>>> GetJournalBranchesAsync() =>
        apiClient.SendAsync<System.Collections.Generic.IReadOnlyList<LS.SharedKernel.Features.Shared.Branches.Dtos.BranchResponse>>(
            HttpMethod.Get,
            "api/v1.0/finance/journal-branches");

    public Task<AppResponse<JournalApprovalProgressResponse>> ApproveJournalAsync(Guid journalId) =>
        apiClient.SendAsync<JournalApprovalProgressResponse>(HttpMethod.Post, $"api/v1.0/finance/journals/{journalId}/approve");

    public Task<AppResponse<JournalApprovalPolicyResponse>> GetJournalApprovalPolicyAsync() =>
        apiClient.SendAsync<JournalApprovalPolicyResponse>(HttpMethod.Get, "api/v1.0/finance/journal-approval-policy");

    public Task<AppResponse<int>> SaveJournalApprovalPolicyAsync(SaveJournalApprovalPolicyRequest request) =>
        apiClient.SendAsync<int>(HttpMethod.Post, "api/v1.0/finance/journal-approval-policy", request);

    public Task<AppResponse<Guid>> GrantApproverCeilingAsync(GrantApproverCeilingRequest request) =>
        apiClient.SendAsync<Guid>(HttpMethod.Post, "api/v1.0/finance/approver-ceilings", request);

    public Task<AppResponse<bool>> RevokeApproverCeilingAsync(Guid ceilingId) =>
        apiClient.SendAsync<bool>(HttpMethod.Post, $"api/v1.0/finance/approver-ceilings/{ceilingId}/revoke");

    public Task<AppResponse<bool>> RejectJournalAsync(Guid journalId, RejectJournalRequest request) =>
        apiClient.SendAsync<bool>(HttpMethod.Post, $"api/v1.0/finance/journals/{journalId}/reject", request);

    public Task<AppResponse<bool>> WithdrawJournalAsync(Guid journalId, WithdrawJournalRequest request) =>
        apiClient.SendAsync<bool>(HttpMethod.Post, $"api/v1.0/finance/journals/{journalId}/withdraw", request);

    public Task<AppResponse<Guid>> ReverseJournalAsync(Guid journalId, ReverseJournalRequest request) =>
        apiClient.SendAsync<Guid>(HttpMethod.Post, $"api/v1.0/finance/journals/{journalId}/reverse", request);

    public Task<AppResponse<PagedResponse<JournalRegisterResponse, Guid>>> GetJournalRegisterAsync(JournalRegisterRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        var query = new System.Collections.Generic.List<string>
        {
            string.Create(System.Globalization.CultureInfo.InvariantCulture, $"page={request.Page}&pageSize={request.PageSize}")
        };

        if (request.From is { } from)
        {
            query.Add(string.Create(System.Globalization.CultureInfo.InvariantCulture, $"from={from:yyyy-MM-dd}"));
        }

        if (request.To is { } to)
        {
            query.Add(string.Create(System.Globalization.CultureInfo.InvariantCulture, $"to={to:yyyy-MM-dd}"));
        }

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            query.Add($"search={Uri.EscapeDataString(request.Search.Trim())}");
        }

        if (request.Kind is { } kind)
        {
            query.Add($"kind={kind}");
        }

        if (request.BranchId is { } branchId)
        {
            query.Add($"branchId={branchId}");
        }

        return apiClient.SendAsync<PagedResponse<JournalRegisterResponse, Guid>>(
            HttpMethod.Get,
            $"api/v1.0/finance/journals?{string.Join('&', query)}");
    }

    public Task<AppResponse<System.Collections.Generic.IReadOnlyList<LS.SharedKernel.Features.Shared.Branches.Dtos.BranchResponse>>> GetRegisterBranchesAsync() =>
        apiClient.SendAsync<System.Collections.Generic.IReadOnlyList<LS.SharedKernel.Features.Shared.Branches.Dtos.BranchResponse>>(
            HttpMethod.Get,
            "api/v1.0/finance/journals/branches");

    public Task<AppResponse<System.Collections.Generic.IEnumerable<AccountingIntegrationErrorResponse>>> GetIntegrationErrorsAsync(string? status = null)
    {
        var url = "api/v1.0/finance/integration-errors";

        if (!string.IsNullOrEmpty(status))
        {
            url += $"?status={Uri.EscapeDataString(status)}";
        }
        return apiClient.SendAsync<System.Collections.Generic.IEnumerable<AccountingIntegrationErrorResponse>>(
            HttpMethod.Get,
            url
        );
    }

    public Task<AppResponse<bool>> RetryIntegrationEventAsync(Guid errorId)
    {
        var url = $"api/v1.0/finance/integration-errors/{errorId}/retry";
        return apiClient.SendAsync<bool>(
            HttpMethod.Post,
            url,
            null // Empty payload for POST to this endpoint
        );
    }

    public Task<AppResponse<System.Collections.Generic.IReadOnlyList<LedgerAccountMappingResponse>>> GetLedgerAccountMappingsAsync()
    {
        return apiClient.SendAsync<System.Collections.Generic.IReadOnlyList<LedgerAccountMappingResponse>>(
            HttpMethod.Get,
            "api/v1.0/finance/ledger-account-mappings");
    }

    public Task<AppResponse<System.Collections.Generic.IReadOnlyList<LedgerSubjectResponse>>> GetLedgerSubjectsAsync()
    {
        return apiClient.SendAsync<System.Collections.Generic.IReadOnlyList<LedgerSubjectResponse>>(
            HttpMethod.Get,
            "api/v1.0/finance/ledger-subjects");
    }

    public Task<AppResponse<Guid>> UpsertLedgerAccountMappingAsync(UpsertLedgerAccountMappingRequest request)
    {
        return apiClient.SendAsync<Guid>(
            HttpMethod.Put,
            "api/v1.0/finance/ledger-account-mappings",
            request);
    }
}
