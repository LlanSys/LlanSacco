using LS.Application.Contracts.Interfaces.Common;
using LS.Application.Features.Membership.Contracts.Interfaces;
using LS.Domain.Features.CheckOff.Contracts;
using LS.Domain.Features.CheckOff.Entities;
using LS.Domain.Shared.Contracts.Common;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.CheckOff.Dtos;
using MediatR;

namespace LS.Application.Features.CheckOff.Commands.Employers;

public sealed record LinkMemberToEmployerCommand(Guid EmployerId, LinkMemberRequest Request) : IRequest<AppResponse<Guid>>, INoCacheInvalidation;

internal sealed class LinkMemberToEmployerCommandHandler(
    ICheckOffUnitOfWork unitOfWork,
    IMemberDirectory members,
    ICurrentTenantProvider tenantProvider,
    ICurrentActorProvider actorProvider,
    IWriteConflicts writeConflicts) : IRequestHandler<LinkMemberToEmployerCommand, AppResponse<Guid>>
{
    public async Task<AppResponse<Guid>> Handle(LinkMemberToEmployerCommand command, CancellationToken cancellationToken)
    {
        var tenantId = tenantProvider.TenantId;

        if (tenantId == Guid.Empty)
        {
            return AppResponses.Failure<Guid>(AppError.Forbidden("A tenant is required."));
        }

        var employer = await unitOfWork.EmployerRepository
            .FirstOrDefaultAsync(e => e.TenantId == tenantId && e.Id == command.EmployerId, cancellationToken)
            .ConfigureAwait(false);

        if (employer is null)
        {
            return AppResponses.NotFound<Guid>(EmployerMessages.NotFound);
        }

        if (!employer.IsActive)
        {
            return AppResponses.Failure<Guid>(AppError.BusinessRule(EmployerMessages.Inactive));
        }

        var memberId = command.Request.MemberId;
        var payrollNumber = command.Request.PayrollNumber.Trim();

        if (!await members.ExistsInTenantAsync(memberId, tenantId, cancellationToken).ConfigureAwait(false))
        {
            return AppResponses.NotFound<Guid>("Member not found.");
        }

        var taken = await unitOfWork.MemberEmploymentRepository.FirstOrDefaultAsync(
            e => e.TenantId == tenantId && e.EmployerId == employer.Id && e.IsActive
                && (e.MemberId == memberId || e.EmployeePayrollNumber == payrollNumber),
            cancellationToken)
            .ConfigureAwait(false);

        if (taken is not null)
        {
            return AppResponses.Conflict<Guid>(taken.MemberId == memberId
                ? $"This member already has payroll number {taken.EmployeePayrollNumber} at {employer.Name}."
                : $"Payroll number {payrollNumber} belongs to another member at {employer.Name}.");
        }

        var employment = MemberEmployment.Create(tenantId, memberId, employer.Id, payrollNumber, actorProvider.ActorId);

        try
        {
            await unitOfWork.MemberEmploymentRepository.CreateAsync(employment, cancellationToken).ConfigureAwait(false);
            await unitOfWork.CompleteAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (writeConflicts.IsConflict(exception))
        {
            return AppResponses.Conflict<Guid>($"Payroll number {payrollNumber} was just given to another member.");
        }

        return AppResponses.Success("Member added.", employment.Id);
    }
}
