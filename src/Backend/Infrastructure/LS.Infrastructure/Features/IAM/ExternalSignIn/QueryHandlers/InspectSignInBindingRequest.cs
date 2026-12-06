using LS.Application.Features.IAM.ExternalSignIn.Queries;
using LS.Domain.Features.IAM.Contracts;
using LS.Infrastructure.Features.IAM.Users.Security;
using LS.SharedKernel.Dtos.Common;
using MediatR;

namespace LS.Infrastructure.Features.IAM.ExternalSignIn.QueryHandlers;

/// <summary>Validates a binding link in the current workspace without consuming it.</summary>
internal sealed class InspectSignInBindingRequest(IIamUnitOfWork unitOfWork, TimeProvider clock)
    : IRequestHandler<InspectSignInBindingRequestQuery, AppResponse<string>>
{
    public async Task<AppResponse<string>> Handle(InspectSignInBindingRequestQuery request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (string.IsNullOrEmpty(request.Ticket) || request.Ticket.Length != SingleUseCredential.Length)
        {
            return AppResponses.Failure<string>(AppError.BusinessRule("This directory link isn't valid."));
        }

        var hash = SingleUseCredential.Hash(request.Ticket);
        var bindingRequest = await unitOfWork.SignInBindingRequestRepository
            .FirstOrDefaultAsync(item => item.TicketHash == hash, cancellationToken)
            .ConfigureAwait(false);

        return bindingRequest is not null && bindingRequest.IsUsable(clock.GetUtcNow())
            ? AppResponses.Success(bindingRequest.Provider)
            : AppResponses.Failure<string>(AppError.BusinessRule("This directory link has expired, was already used or isn't valid."));
    }
}
