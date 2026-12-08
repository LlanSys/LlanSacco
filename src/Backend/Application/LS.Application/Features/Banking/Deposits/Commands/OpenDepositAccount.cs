using LS.Application.Features.Banking.Deposits.Handlers;
using LS.Domain.Features.Banking.Contracts;
using LS.Domain.Features.Banking.Deposits.Entities;
using LS.Domain.Shared.Contracts.Common;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.Banking.Deposits.Dtos;
using MediatR;
using System;
using System.Threading;
using System.Threading.Tasks;
using LS.Application.Contracts.Interfaces.Common;
using LS.Application.Features.Membership.Contracts.Interfaces;

namespace LS.Application.Features.Banking.Deposits.Commands;

public record OpenDepositAccountCommand(OpenDepositAccountRequest Request) : IRequest<AppResponse<DepositAccountResponse>>, INoCacheInvalidation;

internal class OpenDepositAccountCommandHandler(
    IBankingUnitOfWork unitOfWork,
    ICurrentActorProvider actorProvider,
    ICurrentTenantProvider tenantProvider,
    IMemberDirectory members)
    : IRequestHandler<OpenDepositAccountCommand, AppResponse<DepositAccountResponse>>
{
    public async Task<AppResponse<DepositAccountResponse>> Handle(OpenDepositAccountCommand command, CancellationToken cancellationToken)
    {
        var request = command.Request;
        var tenantId = tenantProvider.TenantId;

        if (!await members.CanPayInAsync(request.MemberId, tenantId, cancellationToken).ConfigureAwait(false))
        {
            return AppResponses.Failure<DepositAccountResponse>(BankingErrors.MemberCannotPayIn);
        }

        var product = await unitOfWork.DepositProductRepository.FindByIdAsync(request.DepositProductId, cancellationToken);

        if (product == null)
        {
            return AppResponses.NotFound<DepositAccountResponse>("Deposit product not found.");
        }

        if (!product.IsActive)
        {
            return AppResponses.Failure<DepositAccountResponse>("Cannot open an account for an inactive product.");
        }

        // Add MaturityDate based on TermMonths
        var maturityDate = DateTimeOffset.UtcNow.AddMonths(product.TermMonths);

        var account = DepositAccount.Create(
            request.MemberId,
            request.DepositProductId,
            maturityDate,
            actorProvider.ActorId.ToString()
        );

        await unitOfWork.DepositAccountRepository.CreateAsync(account, cancellationToken);
        await unitOfWork.CompleteAsync(cancellationToken);

        var response = new DepositAccountResponse(
            account.Id,
            account.MemberId,
            account.DepositProductId,
            account.Balance,
            account.AccruedInterest,
            account.MaturityDate,
            account.IsActive
        );

        return AppResponses.Success("Deposit account opened successfully.", response);
    }
}
