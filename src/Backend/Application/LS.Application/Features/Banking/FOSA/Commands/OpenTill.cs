using FluentValidation;
using LS.Domain.Features.Banking.Contracts;
using LS.Domain.Features.Banking.FOSA.Enums;
using LS.SharedKernel.Dtos.Common;
using MediatR;
using System.Threading;
using System.Threading.Tasks;
using LS.Application.Contracts.Interfaces.Common;

namespace LS.Application.Features.Banking.FOSA.Commands;

public record OpenTillCommand(Guid TellerTillId, Guid TellerUserId) : IRequest<AppResponse<bool>>, INoCacheInvalidation;

internal class OpenTillCommandHandler(IBankingUnitOfWork unitOfWork) : IRequestHandler<OpenTillCommand, AppResponse<bool>>
{
    public async Task<AppResponse<bool>> Handle(OpenTillCommand request, CancellationToken cancellationToken)
    {
        var till = await unitOfWork.TellerTillRepository.FindByIdAsync(request.TellerTillId, cancellationToken).ConfigureAwait(false);

        if (till is null)
        {
            return AppResponses.NotFound<bool>("Teller till not found.");
        }

        if (till.Status == TillStatus.Open)
        {
            return AppResponses.Failure<bool>("Teller till is already open.");
        }

        if (await unitOfWork.TellerTillRepository
            .AnyAsync(t => t.Status == TillStatus.Open && t.AssignedTellerUserId == request.TellerUserId, cancellationToken)
            .ConfigureAwait(false))
        {
            return AppResponses.Failure<bool>(AppError.BusinessRule("This teller already has an open till."));
        }

        till.AssignedTellerUserId = request.TellerUserId;
        till.Status = TillStatus.Open;
        till.OpenedAt = DateTimeOffset.UtcNow;

        await unitOfWork.TellerTillRepository.UpdateAsync(till, cancellationToken).ConfigureAwait(false);
        await unitOfWork.CompleteAsync(cancellationToken).ConfigureAwait(false);

        return AppResponses.Success<bool>("Till opened successfully.", true);
    }
}
