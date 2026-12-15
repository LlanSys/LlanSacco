using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.Shared.Branches.Dtos;
using LS.UI.Blazor.Features.Shared.BackendApi.Contracts.Interfaces;
using LS.UI.Rcl.Features.Shared.Branches.Contracts.Interfaces;

namespace LS.UI.Blazor.Features.Shared.Branches.Contracts.Implementations;

internal sealed class BranchService(IBackendApiClient apiClient) : IBranchService
{
    private const string Root = "api/v1.0/shared/branches";
    private const string Unavailable = "The branch service is unavailable. Please try again.";
    private const string TimedOut = "The branch service timed out. Please try again.";

    public Task<AppResponse<IReadOnlyList<BranchResponse>>> GetAsync(bool includeInactive) =>
        apiClient.SendAsync<IReadOnlyList<BranchResponse>>(
            HttpMethod.Get,
            $"{Root}?includeInactive={(includeInactive ? "true" : "false")}",
            unavailableMessage: Unavailable,
            timeoutMessage: TimedOut);

    public Task<AppResponse<BranchResponse>> CreateAsync(SaveBranchRequest request) =>
        apiClient.SendAsync<BranchResponse>(HttpMethod.Post, Root, request, unavailableMessage: Unavailable, timeoutMessage: TimedOut);

    public Task<AppResponse<BranchResponse>> UpdateAsync(Guid id, SaveBranchRequest request) =>
        apiClient.SendAsync<BranchResponse>(
            HttpMethod.Put, $"{Root}/{id}", request, unavailableMessage: Unavailable, timeoutMessage: TimedOut);

    public Task<AppResponse<BranchResponse>> SetActiveAsync(Guid id, bool isActive) =>
        apiClient.SendAsync<BranchResponse>(
            HttpMethod.Post,
            $"{Root}/{id}/{(isActive ? "reactivate" : "deactivate")}",
            unavailableMessage: Unavailable,
            timeoutMessage: TimedOut);

    public Task<AppResponse<BranchResponse>> MakeHeadOfficeAsync(Guid id) =>
        apiClient.SendAsync<BranchResponse>(
            HttpMethod.Post, $"{Root}/{id}/head-office", unavailableMessage: Unavailable, timeoutMessage: TimedOut);

    public Task<AppResponse<StaffBranchesResponse>> GetStaffBranchesAsync(string userId) =>
        apiClient.SendAsync<StaffBranchesResponse>(
            HttpMethod.Get, $"{Root}/staff/{Uri.EscapeDataString(userId)}", unavailableMessage: Unavailable, timeoutMessage: TimedOut);

    public Task<AppResponse<bool>> AssignStaffAsync(string userId, AssignStaffBranchRequest request) =>
        apiClient.SendAsync<bool>(
            HttpMethod.Post,
            $"{Root}/staff/{Uri.EscapeDataString(userId)}",
            request,
            unavailableMessage: Unavailable,
            timeoutMessage: TimedOut);

    public Task<AppResponse<bool>> UnassignStaffAsync(string userId, Guid branchId) =>
        apiClient.SendAsync<bool>(
            HttpMethod.Delete,
            $"{Root}/staff/{Uri.EscapeDataString(userId)}/{branchId}",
            unavailableMessage: Unavailable,
            timeoutMessage: TimedOut);

    public Task<AppResponse<bool>> SetPrimaryAsync(string userId, Guid branchId) =>
        apiClient.SendAsync<bool>(
            HttpMethod.Post,
            $"{Root}/staff/{Uri.EscapeDataString(userId)}/{branchId}/primary",
            unavailableMessage: Unavailable,
            timeoutMessage: TimedOut);
}
