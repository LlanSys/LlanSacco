using LS.Application.Contracts.Interfaces.Common;
using LS.Domain.Features.CheckOff.Contracts;
using LS.Domain.Features.CheckOff.Entities;
using LS.Domain.Shared.Contracts.Common;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.CheckOff.Dtos;
using MediatR;

namespace LS.Application.Features.CheckOff.Commands.Employers;

public sealed record RegisterEmployerCommand(EmployerRequest Request) : IRequest<AppResponse<Guid>>, INoCacheInvalidation;

internal sealed class RegisterEmployerCommandHandler(
    ICheckOffUnitOfWork unitOfWork,
    ICurrentTenantProvider tenantProvider,
    ICurrentActorProvider actorProvider,
    IWriteConflicts writeConflicts) : IRequestHandler<RegisterEmployerCommand, AppResponse<Guid>>
{
    public async Task<AppResponse<Guid>> Handle(RegisterEmployerCommand command, CancellationToken cancellationToken)
    {
        var tenantId = tenantProvider.TenantId;

        if (tenantId == Guid.Empty)
        {
            return AppResponses.Failure<Guid>(AppError.Forbidden("A tenant is required."));
        }

        var request = command.Request;
        var name = request.Name.Trim();

        if (await unitOfWork.EmployerRepository.AnyAsync(e => e.TenantId == tenantId && e.Name == name, cancellationToken).ConfigureAwait(false))
        {
            return AppResponses.Conflict<Guid>(EmployerMessages.NameTaken(name));
        }

        var employer = Employer.Create(
            tenantId, name, request.ContactPerson.Trim(), request.Email.Trim(), request.PhoneNumber.Trim(), actorProvider.ActorId);

        employer.IsActive = request.IsActive;

        try
        {
            await unitOfWork.EmployerRepository.CreateAsync(employer, cancellationToken).ConfigureAwait(false);
            await unitOfWork.CompleteAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (writeConflicts.IsConflict(exception))
        {
            return AppResponses.Conflict<Guid>(EmployerMessages.NameTaken(name));
        }

        return AppResponses.Success("Employer added.", employer.Id);
    }
}
