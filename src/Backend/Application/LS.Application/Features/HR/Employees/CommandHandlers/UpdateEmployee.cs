using LS.Application.Contracts.Interfaces.Common;
using LS.Application.Features.HR.Employees.Mappings;
using LS.Application.Utilities;
using LS.Domain.Features.HR.Contracts;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.HR.Employees.Dtos;
using LS.SharedKernel.Features.Shared.Phone;
using MediatR;
using Microsoft.Extensions.Logging;

namespace LS.Application.Features.HR.Employees.CommandHandlers;

public sealed record UpdateEmployeeCommand(Guid Id, UpdateEmployeeRequest Request, string UserId)
    : IRequest<AppResponse<EmployeeResponse>>, INoCacheInvalidation;

internal sealed class UpdateEmployeeCommandHandler(IHrUnitOfWork unitOfWork, ILogger<UpdateEmployeeCommandHandler> logger)
    : IRequestHandler<UpdateEmployeeCommand, AppResponse<EmployeeResponse>>
{
    public async Task<AppResponse<EmployeeResponse>> Handle(UpdateEmployeeCommand command, CancellationToken cancellationToken)
    {
        try
        {
            var request = command.Request;
            var employee = await unitOfWork.EmployeeRepository.FindByIdAsync(command.Id, cancellationToken).ConfigureAwait(false);
            if (employee is null)
            {
                return AppResponses.NotFound<EmployeeResponse>("Employee not found.");
            }

            var duplicateEmail = await unitOfWork.EmployeeRepository
                .AnyAsync(existing => existing.Id != command.Id && existing.Email == request.Email, cancellationToken)
                .ConfigureAwait(false);

            if (duplicateEmail)
            {
                return AppResponses.Failure<EmployeeResponse>($"Employee email {request.Email} is already in use.");
            }

            var phone = PhoneNumberFormatter.Normalize(
                request.CountryCode,
                request.PhoneNationalNumber,
                request.PhoneNumber);

            employee.Update(
                employee.Number,
                request.Email,
                request.FirstName,
                request.LastName,
                request.IdNumber,
                phone.CountryCode,
                phone.NationalNumber,
                phone.E164,
                request.DepartmentId,
                request.ManagerId,
                command.UserId);

            await unitOfWork.EmployeeRepository.UpdateAsync(employee, cancellationToken).ConfigureAwait(false);
            await unitOfWork.CompleteAsync(cancellationToken).ConfigureAwait(false);

            return AppResponses.Success("Employee updated.", employee.ToEmployeeResponse());
        }
        catch (Exception ex)
        {
            LogDefinitions.LogEmployeeRegistrationFailed(logger, command.Request.Email, ex);
            throw;
        }
    }
}
