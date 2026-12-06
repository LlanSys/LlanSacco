using FluentValidation;
using LS.Domain.Features.CheckOff.Contracts;
using LS.Domain.Features.CheckOff.Entities;
using LS.Domain.Shared.Contracts.Specifications;
using LS.SharedKernel.Dtos.Common;
using MediatR;
using Microsoft.Extensions.Logging;
using LS.Application.Contracts.Interfaces.Common;

namespace LS.Application.Features.CheckOff.Commands.Employers;

public record RegisterEmployerCommand(
    string Name,
    string ContactPerson,
    string Email,
    string PhoneNumber) : IRequest<AppResponse<Guid>>, INoCacheInvalidation;

internal sealed class RegisterEmployerCommandHandler(
    ICheckOffUnitOfWork unitOfWork,
    ILogger<RegisterEmployerCommandHandler> logger)
    : IRequestHandler<RegisterEmployerCommand, AppResponse<Guid>>
{
    public async Task<AppResponse<Guid>> Handle(RegisterEmployerCommand request, CancellationToken cancellationToken)
    {
        return await unitOfWork.ExecuteInTransactionAsync(async () =>
        {
            var existingEmployer = await unitOfWork.EmployerRepository.FirstOrDefaultAsync(
                e => e.Name == request.Name, cancellationToken);

            if (existingEmployer != null)
            {
                return AppResponses.Conflict<Guid>($"An employer with name '{request.Name}' already exists.");
            }

            var employer = Employer.Create(
                Guid.Empty, // Placeholder for TenantId
                request.Name,
                request.ContactPerson, // Contact person
                request.Email,
                request.PhoneNumber,
                "System"); // CreatedBy

            await unitOfWork.EmployerRepository.CreateAsync(employer, cancellationToken);

            // Let BaseUnitOfWork handle the SaveChanges inside ExecuteInTransactionAsync
            return new AppResponse<Guid>(employer.Id, "Employer registered successfully.");
        }, cancellationToken);
    }
}
