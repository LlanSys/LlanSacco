using LS.SharedKernel.Dtos.Banking.FOSA;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.Banking.Ledger.Dtos;
using LS.SharedKernel.Features.Banking.Settings.Dtos;
using LS.UI.Blazor.Features.Banking.Contracts.Interfaces;
using LS.UI.Blazor.Features.Shared.BackendApi.Contracts.Interfaces;

namespace LS.UI.Blazor.Features.Banking.Contracts.Implementations;

internal sealed class BankingOperationsService(IBackendApiClient apiClient) : IBankingOperationsService
{
    private const string Tellers = "api/banking/fosa/tellers";
    private const string Accounts = "api/banking/fosa/accounts";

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

    private static string PastTransactions(DateTimeOffset from) =>
        $"api/banking/past-transactions?from={Uri.EscapeDataString(from.ToUniversalTime().ToString("O"))}";
}
