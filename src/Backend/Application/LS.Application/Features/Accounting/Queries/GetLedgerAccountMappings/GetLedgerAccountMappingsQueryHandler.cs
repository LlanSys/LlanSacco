using LS.Domain.Features.Accounting.Contracts;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.Accounting.Dtos;
using MediatR;

namespace LS.Application.Features.Accounting.Queries.GetLedgerAccountMappings;

internal sealed class GetLedgerAccountMappingsQueryHandler(IAccountingUnitOfWork unitOfWork)
    : IRequestHandler<GetLedgerAccountMappingsQuery, AppResponse<IReadOnlyList<LedgerAccountMappingResponse>>>
{
    public async Task<AppResponse<IReadOnlyList<LedgerAccountMappingResponse>>> Handle(GetLedgerAccountMappingsQuery request, CancellationToken cancellationToken)
    {
        var mappings = await unitOfWork.LedgerAccountMappingRepository.ListAsync(
            q => q.OrderBy(m => m.Subject).ThenBy(m => m.SubjectId).Select(m => new LedgerAccountMappingResponse
            {
                Id = m.Id,
                Subject = m.Subject,
                SubjectId = m.SubjectId,
                ControlGlAccountId = m.ControlGlAccountId,
                ControlAccountCode = m.ControlAccount != null ? m.ControlAccount.AccountCode : null,
                ControlAccountName = m.ControlAccount != null ? m.ControlAccount.AccountName : null,
                InterestGlAccountId = m.InterestGlAccountId,
                InterestAccountCode = m.InterestAccount != null ? m.InterestAccount.AccountCode : null,
                InterestAccountName = m.InterestAccount != null ? m.InterestAccount.AccountName : null,
                Description = m.Description,
                UpdatedAt = m.UpdatedAt ?? m.CreatedAt,
                UpdatedBy = m.UpdatedBy ?? m.CreatedBy
            }),
            cancellationToken)
            .ConfigureAwait(false);

        return AppResponses.Success<IReadOnlyList<LedgerAccountMappingResponse>>(mappings);
    }
}
