using FluentValidation;
using LS.Domain.Features.Banking.Contracts;
using LS.Domain.Features.Banking.FOSA.Entities;
using LS.Domain.Shared.Contracts.Common;
using LS.SharedKernel.Dtos.Common;
using MediatR;
using System.Threading;
using System.Threading.Tasks;
using LS.Application.Contracts.Interfaces.Common;
using LS.Application.Features.Membership.Contracts.Interfaces;

namespace LS.Application.Features.Banking.FOSA.Commands;

public record OpenFosaAccountCommand(Guid MemberId) : IRequest<AppResponse<Guid>>, INoCacheInvalidation;

internal class OpenFosaAccountCommandHandler(
    IBankingUnitOfWork unitOfWork,
    ICurrentTenantProvider tenantProvider,
    IMemberDirectory members) : IRequestHandler<OpenFosaAccountCommand, AppResponse<Guid>>
{
    public async Task<AppResponse<Guid>> Handle(OpenFosaAccountCommand request, CancellationToken cancellationToken)
    {
        var tenantId = tenantProvider.TenantId;

        if (!await members.CanPayInAsync(request.MemberId, tenantId, cancellationToken).ConfigureAwait(false))
        {
            return AppResponses.Failure<Guid>(BankingErrors.MemberCannotPayIn);
        }

        if (await unitOfWork.FosaAccountRepository.AnyAsync(a => a.MemberId == request.MemberId, cancellationToken).ConfigureAwait(false))
        {
            return AppResponses.Conflict<Guid>("The member already has a FOSA account.");
        }

        // The start of a member id is a timestamp shared by members added together; its end is random.
        var accountNumber = $"FOSA-{request.MemberId.ToString("N")[^10..].ToUpperInvariant()}";

        var account = FosaAccount.Create(request.MemberId, accountNumber, "System"); // Or map CreatedBy from CurrentActor

        await unitOfWork.FosaAccountRepository.CreateAsync(account, cancellationToken).ConfigureAwait(false);
        await unitOfWork.CompleteAsync(cancellationToken).ConfigureAwait(false);

        return AppResponses.Success<Guid>("FOSA Account opened successfully.", account.Id);
    }
}
