using LS.SharedKernel.Dtos.Banking.FOSA;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.Banking.Ledger.Dtos;
using LS.SharedKernel.Features.Banking.Reversals.Dtos;
using LS.SharedKernel.Features.Banking.Settings.Dtos;
using LS.UI.Blazor.Features.Banking.Contracts.Interfaces;
using LS.UI.Blazor.Features.Shared.BackendApi.Contracts.Interfaces;
using System.Globalization;

namespace LS.UI.Blazor.Features.Banking.Contracts.Implementations;

internal sealed class BankingOperationsService(IBackendApiClient apiClient) : IBankingOperationsService
{
    private const string Tellers = "api/banking/fosa/tellers";
    private const string Accounts = "api/banking/fosa/accounts";
    private const string Reversals = "api/banking/reversals";

    public Task<AppResponse<BankingSettingsDto>> GetSettingsAsync() =>
        apiClient.SendAsync<BankingSettingsDto>(HttpMethod.Get, "api/banking/settings");

    public Task<AppResponse<bool>> SaveSettingsAsync(BankingSettingsDto settings) =>
        apiClient.SendAsync<bool>(HttpMethod.Put, "api/banking/settings", settings);

    public Task<AppResponse<TellerDeskResponse>> GetTellerDeskAsync() => apiClient.SendAsync<TellerDeskResponse>(HttpMethod.Get, Tellers);

    public Task<AppResponse<Guid>> CreateTillAsync(CreateTillRequest request) =>
        apiClient.SendAsync<Guid>(HttpMethod.Post, $"{Tellers}/tills", request);

    public Task<AppResponse<Guid>> CreateVaultAsync(CreateVaultRequest request) =>
        apiClient.SendAsync<Guid>(HttpMethod.Post, $"{Tellers}/vaults", request);

    public Task<AppResponse<bool>> OpenTillAsync(OpenTillRequest request) =>
        apiClient.SendAsync<bool>(HttpMethod.Post, $"{Tellers}/open", request);

    public Task<AppResponse<Guid>> CloseTillAsync(CloseTillRequest request) =>
        apiClient.SendAsync<Guid>(HttpMethod.Post, $"{Tellers}/close", request);

    public Task<AppResponse<bool>> ReturnToVaultAsync(VaultTransferRequest request) =>
        apiClient.SendAsync<bool>(HttpMethod.Post, $"{Tellers}/vault-transfer", request);

    public Task<AppResponse<bool>> MoveCashAsync(MoveCashRequest request) =>
        apiClient.SendAsync<bool>(HttpMethod.Post, $"{Tellers}/cash", request);

    public Task<AppResponse<List<FosaAccountResponse>>> GetFosaAccountsAsync(Guid memberId) =>
        apiClient.SendAsync<List<FosaAccountResponse>>(HttpMethod.Get, $"{Accounts}/members/{memberId}");

    public Task<AppResponse<Guid>> OpenFosaAccountAsync(OpenFosaAccountRequest request) =>
        apiClient.SendAsync<Guid>(HttpMethod.Post, $"{Accounts}/open", request);

    public Task<AppResponse<bool>> PostCounterCashAsync(OtcTransactionRequest request) =>
        apiClient.SendAsync<bool>(HttpMethod.Post, $"{Accounts}/transactions/otc", request);

    public Task<AppResponse<List<PastTransactionsResponse>>> GetPastTransactionsAsync(DateTimeOffset from) =>
        apiClient.SendAsync<List<PastTransactionsResponse>>(HttpMethod.Get, PastTransactions(from));

    public Task<AppResponse<int>> PostPastTransactionsAsync(DateTimeOffset from) =>
        apiClient.SendAsync<int>(HttpMethod.Post, PastTransactions(from));

    public Task<AppResponse<PagedResponse<BankingTransactionResponse, Guid>>> GetTransactionsAsync(BankingTransactionsRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        List<string> query = [string.Create(CultureInfo.InvariantCulture, $"page={request.Page}&pageSize={request.PageSize}")];

        if (request.From is { } from)
        {
            query.Add(string.Create(CultureInfo.InvariantCulture, $"from={from:yyyy-MM-dd}"));
        }

        if (request.To is { } to)
        {
            query.Add(string.Create(CultureInfo.InvariantCulture, $"to={to:yyyy-MM-dd}"));
        }

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            query.Add($"search={Uri.EscapeDataString(request.Search.Trim())}");
        }

        if (request.Kind is { Length: > 0 } kind)
        {
            query.Add($"kind={Uri.EscapeDataString(kind)}");
        }

        return apiClient.SendAsync<PagedResponse<BankingTransactionResponse, Guid>>(
            HttpMethod.Get, $"api/banking/transactions?{string.Join('&', query)}");
    }

    public Task<AppResponse<PagedResponse<BankingReversalResponse, Guid>>> GetReversalsAsync(BankingReversalsRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        return apiClient.SendAsync<PagedResponse<BankingReversalResponse, Guid>>(
            HttpMethod.Get,
            string.Create(
                CultureInfo.InvariantCulture,
                $"{Reversals}?pendingOnly={request.PendingOnly}&page={request.Page}&pageSize={request.PageSize}"));
    }

    public Task<AppResponse<List<ReversalTillResponse>>> GetReversalTillsAsync() =>
        apiClient.SendAsync<List<ReversalTillResponse>>(HttpMethod.Get, $"{Reversals}/tills");

    public Task<AppResponse<Guid>> RequestReversalAsync(RequestBankingReversalRequest request) =>
        apiClient.SendAsync<Guid>(HttpMethod.Post, Reversals, request);

    public Task<AppResponse<bool>> ApproveReversalAsync(Guid id, ApproveBankingReversalRequest request) =>
        apiClient.SendAsync<bool>(HttpMethod.Post, $"{Reversals}/{id}/approve", request);

    public Task<AppResponse<bool>> RejectReversalAsync(Guid id, DecideBankingReversalRequest request) =>
        apiClient.SendAsync<bool>(HttpMethod.Post, $"{Reversals}/{id}/reject", request);

    public Task<AppResponse<bool>> WithdrawReversalAsync(Guid id, DecideBankingReversalRequest request) =>
        apiClient.SendAsync<bool>(HttpMethod.Post, $"{Reversals}/{id}/withdraw", request);

    private static string PastTransactions(DateTimeOffset from) =>
        $"api/banking/past-transactions?from={Uri.EscapeDataString(from.ToUniversalTime().ToString("O"))}";
}
