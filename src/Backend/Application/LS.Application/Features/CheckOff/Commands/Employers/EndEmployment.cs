using LS.Application.Contracts.Interfaces.Common;
using LS.Domain.Features.CheckOff.Contracts;
using LS.Domain.Shared.Contracts.Common;
using LS.SharedKernel.Dtos.Common;
using MediatR;

namespace LS.Application.Features.CheckOff.Commands.Employers;

/// <summary>The member no longer works there. Earlier deductions keep their record.</summary>
public sealed record EndEmploymentCommand(Guid EmploymentId) : IRequest<AppResponse<bool>>, INoCacheInvalidation;

internal sealed class EndEmploymentCommandHandler(ICheckOffUnitOfWork unitOfWork, ICurrentTenantProvider tenantProvider)
    : IRequestHandler<EndEmploymentCommand, AppResponse<bool>>
{
    public Task<AppResponse<bool>> Handle(EndEmploymentCommand command, CancellationToken cancellationToken) =>
        unitOfWork.ExecuteInTransactionAsync(
            async () =>
            {
                var tenantId = tenantProvider.TenantId;
                var employment = await unitOfWork.MemberEmploymentRepository
                    .FirstOrDefaultAsync(e => e.TenantId == tenantId && e.Id == command.EmploymentId && e.IsActive, cancellationToken)
                    .ConfigureAwait(false);

                if (employment is null)
                {
                    return AppResponses.NotFound<bool>("This member is not linked to the employer.");
                }

                var instruction = await unitOfWork.CheckoffInstructionRepository
                    .FirstOrDefaultAsync(i => i.TenantId == tenantId && i.MemberEmploymentId == employment.Id && i.IsActive, cancellationToken)
                    .ConfigureAwait(false);

                if (instruction is not null)
                {
                    instruction.IsActive = false;
                    await unitOfWork.CheckoffInstructionRepository.UpdateAsync(instruction, cancellationToken).ConfigureAwait(false);
                }

                employment.IsActive = false;
                await unitOfWork.MemberEmploymentRepository.UpdateAsync(employment, cancellationToken).ConfigureAwait(false);
                return AppResponses.Success("Member removed from the employer.", true);
            },
            cancellationToken);
}
