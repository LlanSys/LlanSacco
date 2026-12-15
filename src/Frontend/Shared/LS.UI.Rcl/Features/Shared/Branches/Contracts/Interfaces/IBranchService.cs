using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.Shared.Branches.Dtos;

namespace LS.UI.Rcl.Features.Shared.Branches.Contracts.Interfaces;

public interface IBranchService
{
    Task<AppResponse<IReadOnlyList<BranchResponse>>> GetAsync(bool includeInactive);
    Task<AppResponse<BranchResponse>> CreateAsync(SaveBranchRequest request);
    Task<AppResponse<BranchResponse>> UpdateAsync(Guid id, SaveBranchRequest request);
    Task<AppResponse<BranchResponse>> SetActiveAsync(Guid id, bool isActive);
    Task<AppResponse<BranchResponse>> MakeHeadOfficeAsync(Guid id);
    Task<AppResponse<StaffBranchesResponse>> GetStaffBranchesAsync(string userId);
    Task<AppResponse<bool>> AssignStaffAsync(string userId, AssignStaffBranchRequest request);
    Task<AppResponse<bool>> UnassignStaffAsync(string userId, Guid branchId);
    Task<AppResponse<bool>> SetPrimaryAsync(string userId, Guid branchId);
}
