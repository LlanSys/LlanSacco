using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.Banking.Dividends.Dtos;
using LS.UI.Blazor.Features.Banking.Contracts.Interfaces;
using LS.UI.Blazor.Features.Shared.BackendApi.Contracts.Interfaces;

namespace LS.UI.Blazor.Features.Banking.Contracts.Implementations;

internal sealed class DividendsService(IBackendApiClient apiClient) : IDividendsService
{
    public Task<AppResponse<List<DividendRunResponse>>> GetRunsAsync() =>
        apiClient.SendAsync<List<DividendRunResponse>>(HttpMethod.Get, "api/banking/dividends");

    public Task<AppResponse<List<DividendAllocationResponse>>> GetAllocationsAsync(Guid runId) =>
        apiClient.SendAsync<List<DividendAllocationResponse>>(HttpMethod.Get, $"api/banking/dividends/{runId}/allocations");

    public Task<AppResponse<DividendSurplusResponse>> GetSurplusAsync(int year, decimal dividend = 0) =>
        apiClient.SendAsync<DividendSurplusResponse>(HttpMethod.Get, FormattableString.Invariant($"api/banking/dividends/surplus/{year}?dividend={dividend}"));

    public Task<AppResponse<bool>> RecordReserveTransferAsync(RecordReserveTransferRequest request) =>
        apiClient.SendAsync<bool>(HttpMethod.Post, "api/banking/dividends/reserve", request);

    public Task<AppResponse<Guid>> PrepareAsync(PrepareDividendRequest request) =>
        apiClient.SendAsync<Guid>(HttpMethod.Post, "api/banking/dividends", request);

    public Task<AppResponse<bool>> ApproveAsync(Guid runId, ApproveDividendRequest request) =>
        apiClient.SendAsync<bool>(HttpMethod.Post, $"api/banking/dividends/{runId}/approve", request);

    public Task<AppResponse<bool>> CancelAsync(Guid runId) =>
        apiClient.SendAsync<bool>(HttpMethod.Post, $"api/banking/dividends/{runId}/cancel");

    public Task<AppResponse<bool>> PayAsync(Guid runId) =>
        apiClient.SendAsync<bool>(HttpMethod.Post, $"api/banking/dividends/{runId}/pay");
}
