using LS.Domain.Features.Shared.Branches.Entities;
using LS.SharedKernel.Features.Shared.Branches.Dtos;

namespace LS.Application.Features.Shared.Branches.Mappings;

internal static class BranchMapping
{
    public static BranchResponse ToResponse(this Branch branch) =>
        new(branch.Id, branch.Code, branch.Name, branch.IsHeadOffice, branch.IsActive);
}
