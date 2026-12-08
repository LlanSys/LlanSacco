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
    public Task<AppResponse<TrialBalanceResponse>> GetTrialBalanceAsync(DateTimeOffset? asOfDate)
    {
        var url = "api/v1.0/finance/trial-balance";

        if (asOfDate.HasValue)
        {
            url += $"?asOfDate={Uri.EscapeDataString(asOfDate.Value.ToString("o"))}";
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

    public Task<AppResponse<IncomeStatementResponse>> GetIncomeStatementAsync(DateTimeOffset? startDate, DateTimeOffset? endDate)
    {
        var url = "api/v1.0/finance/income-statement";

        var queryParams = new System.Collections.Generic.List<string>();

        if (startDate.HasValue)
        {
            queryParams.Add($"startDate={Uri.EscapeDataString(startDate.Value.ToString("o"))}");
        }

        if (endDate.HasValue)
        {
            queryParams.Add($"endDate={Uri.EscapeDataString(endDate.Value.ToString("o"))}");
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

    public Task<AppResponse<BalanceSheetResponse>> GetBalanceSheetAsync(DateTimeOffset? asOfDate)
    {
        var url = "api/v1.0/finance/balance-sheet";

        if (asOfDate.HasValue)
        {
            url += $"?asOfDate={Uri.EscapeDataString(asOfDate.Value.ToString("o"))}";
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

    public Task<AppResponse<Guid>> PostJournalAsync(CreateJournalRequest request)
    {
        var url = "api/v1.0/finance/journals";
        return apiClient.SendAsync<Guid>(
            HttpMethod.Post,
            url,
            request
        );
    }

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

    public Task<AppResponse<System.Collections.Generic.IReadOnlyList<GlMappingResponse>>> GetGlMappingsAsync()
    {
        return apiClient.SendAsync<System.Collections.Generic.IReadOnlyList<GlMappingResponse>>(
            HttpMethod.Get,
            "api/v1.0/finance/gl-mappings");
    }

    public Task<AppResponse<Guid>> UpsertGlMappingAsync(string transactionTypeCode, UpsertGlMappingRequest request)
    {
        return apiClient.SendAsync<Guid>(
            HttpMethod.Put,
            $"api/v1.0/finance/gl-mappings/{Uri.EscapeDataString(transactionTypeCode)}",
            request);
    }

    public Task<AppResponse<System.Collections.Generic.IReadOnlyList<LedgerAccountMappingResponse>>> GetLedgerAccountMappingsAsync()
    {
        return apiClient.SendAsync<System.Collections.Generic.IReadOnlyList<LedgerAccountMappingResponse>>(
            HttpMethod.Get,
            "api/v1.0/finance/ledger-account-mappings");
    }

    public Task<AppResponse<Guid>> UpsertLedgerAccountMappingAsync(UpsertLedgerAccountMappingRequest request)
    {
        return apiClient.SendAsync<Guid>(
            HttpMethod.Put,
            "api/v1.0/finance/ledger-account-mappings",
            request);
    }
}
