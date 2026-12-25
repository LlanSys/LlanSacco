using LS.Application.Contracts.Interfaces.Common;
using LS.Domain.Features.CheckOff.Contracts;
using LS.Domain.Shared.Contracts.Common;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.CheckOff.Dtos;
using MediatR;

namespace LS.Application.Features.CheckOff.Commands.Employers;

public sealed record UpdateEmployerCommand(Guid EmployerId, EmployerRequest Request) : IRequest<AppResponse<bool>>, INoCacheInvalidation;

internal sealed class UpdateEmployerCommandHandler(
    ICheckOffUnitOfWork unitOfWork,
    ICurrentTenantProvider tenantProvider,
    IWriteConflicts writeConflicts) : IRequestHandler<UpdateEmployerCommand, AppResponse<bool>>
{
    public async Task<AppResponse<bool>> Handle(UpdateEmployerCommand command, CancellationToken cancellationToken)
    {
        var tenantId = tenantProvider.TenantId;
        var employer = await unitOfWork.EmployerRepository
            .FirstOrDefaultAsync(e => e.TenantId == tenantId && e.Id == command.EmployerId, cancellationToken)
            .ConfigureAwait(false);

        if (employer is null)
        {
            return AppResponses.NotFound<bool>(EmployerMessages.NotFound);
        }

        var request = command.Request;
        var name = request.Name.Trim();

        if (await unitOfWork.EmployerRepository
            .AnyAsync(e => e.TenantId == tenantId && e.Name == name && e.Id != employer.Id, cancellationToken)
            .ConfigureAwait(false))
        {
            return AppResponses.Conflict<bool>(EmployerMessages.NameTaken(name));
        }

        employer.Name = name;
        employer.ContactPerson = request.ContactPerson.Trim();
        employer.Email = request.Email.Trim();
        employer.PhoneNumber = request.PhoneNumber.Trim();
        employer.IsActive = request.IsActive;

        try
        {
            await unitOfWork.EmployerRepository.UpdateAsync(employer, cancellationToken).ConfigureAwait(false);
            await unitOfWork.CompleteAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (writeConflicts.IsConflict(exception))
        {
            return AppResponses.Conflict<bool>("Someone else changed this employer. Refresh and try again.");
        }

        return AppResponses.Success("Employer saved.", true);
    }
}
