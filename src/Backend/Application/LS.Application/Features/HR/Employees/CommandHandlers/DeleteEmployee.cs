using LS.Application.Contracts.Interfaces.Common;
using LS.Application.Utilities;
using LS.Domain.Features.HR.Contracts;
using LS.SharedKernel.Dtos.Common;
using MediatR;
using Microsoft.Extensions.Logging;

namespace LS.Application.Features.HR.Employees.CommandHandlers;

public sealed record DeleteEmployeeCommand(Guid Id, string UserId)
    : IRequest<AppResponse<bool>>, INoCacheInvalidation;

internal sealed class DeleteEmployeeCommandHandler(IHrUnitOfWork unitOfWork, ILogger<DeleteEmployeeCommandHandler> logger)
    : IRequestHandler<DeleteEmployeeCommand, AppResponse<bool>>
{
    public async Task<AppResponse<bool>> Handle(DeleteEmployeeCommand command, CancellationToken cancellationToken)
    {
        try
        {
            var employee = await unitOfWork.EmployeeRepository.FindByIdAsync(command.Id, cancellationToken).ConfigureAwait(false);
            if (employee is null)
            {
                return AppResponses.NotFound<bool>("Employee not found.");
            }

            await unitOfWork.EmployeeRepository.SoftDeleteAsync(command.Id, cancellationToken).ConfigureAwait(false);
            var saved = await unitOfWork.CompleteAsync(cancellationToken).ConfigureAwait(false) > 0;

            return saved
                ? AppResponses.Success("Employee deleted.", true)
                : AppResponses.Failure<bool>("Failed to delete employee.");
        }
        catch (Exception ex)
        {
            LogDefinitions.LogStaffMembersFetchFailed(logger, ex);
            throw;
        }
    }
}
