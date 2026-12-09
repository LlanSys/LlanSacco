using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.Banking.Dividends.Dtos;

namespace LS.UI.Blazor.Features.Banking.Contracts.Interfaces;

internal interface IDividendsService
{
    Task<AppResponse<List<DividendRunResponse>>> GetRunsAsync();
    Task<AppResponse<List<DividendAllocationResponse>>> GetAllocationsAsync(Guid runId);
    Task<AppResponse<DividendSurplusResponse>> GetSurplusAsync(int year);
    Task<AppResponse<Guid>> PrepareAsync(PrepareDividendRequest request);
    Task<AppResponse<bool>> ApproveAsync(Guid runId, ApproveDividendRequest request);
    Task<AppResponse<bool>> CancelAsync(Guid runId);
    Task<AppResponse<bool>> PayAsync(Guid runId);
}
