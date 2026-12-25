using LS.Application.Contracts.Interfaces.Common;
using LS.Application.Features.Loans.Contracts.Interfaces;
using LS.Domain.Features.CheckOff.Contracts;
using LS.Domain.Features.CheckOff.Entities;
using LS.Domain.Shared.Contracts.Common;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.CheckOff.Dtos;
using MediatR;

namespace LS.Application.Features.CheckOff.Commands.Employers;

/// <summary>Sets how the member's deduction is split when the employer's file gives only a total.</summary>
public sealed record SetCheckoffInstructionCommand(Guid EmploymentId, CheckoffInstructionRequest Request)
    : IRequest<AppResponse<bool>>, INoCacheInvalidation;

internal sealed class SetCheckoffInstructionCommandHandler(
    ICheckOffUnitOfWork unitOfWork,
    ILoanOwnershipQueries loans,
    ICurrentTenantProvider tenantProvider,
    ICurrentActorProvider actorProvider) : IRequestHandler<SetCheckoffInstructionCommand, AppResponse<bool>>
{
    public Task<AppResponse<bool>> Handle(SetCheckoffInstructionCommand command, CancellationToken cancellationToken) =>
        unitOfWork.ExecuteInTransactionAsync(() => SetAsync(command, cancellationToken), cancellationToken);

    private async Task<AppResponse<bool>> SetAsync(SetCheckoffInstructionCommand command, CancellationToken cancellationToken)
    {
        var tenantId = tenantProvider.TenantId;
        var employment = await unitOfWork.MemberEmploymentRepository
            .FirstOrDefaultAsync(e => e.TenantId == tenantId && e.Id == command.EmploymentId && e.IsActive, cancellationToken)
            .ConfigureAwait(false);

        if (employment is null)
        {
            return AppResponses.NotFound<bool>("This member is not linked to the employer.");
        }

        var request = command.Request;
        var loanNumber = request.LoanAmount > 0 ? request.LoanNumber?.Trim() : null;

        if (loanNumber is not null)
        {
            var found = await loans.FindByNumbersAsync(tenantId, [loanNumber], cancellationToken).ConfigureAwait(false);

            if (!found.TryGetValue(loanNumber, out var loan) || loan.MemberId != employment.MemberId)
            {
                return AppResponses.Failure<bool>(AppError.BusinessRule($"This member has no loan {loanNumber}."));
            }
        }

        var instruction = await unitOfWork.CheckoffInstructionRepository
            .FirstOrDefaultAsync(i => i.TenantId == tenantId && i.MemberEmploymentId == employment.Id && i.IsActive, cancellationToken)
            .ConfigureAwait(false);

        var isRemoved = request.Savings + request.Shares + request.LoanAmount == 0;

        if (instruction is null && isRemoved)
        {
            return AppResponses.Success(true);
        }

        var isNew = instruction is null;
        instruction ??= CheckoffInstruction.Create(tenantId, employment.Id, 0, 0, actorProvider.ActorId);
        instruction.IsActive = !isRemoved;

        if (!isRemoved)
        {
            instruction.ExpectedSavingsAmount = request.Savings;
            instruction.ExpectedSharesAmount = request.Shares;
            instruction.ExpectedLoanAmount = request.LoanAmount;
            instruction.LoanNumber = loanNumber;
        }

        if (isNew)
        {
            await unitOfWork.CheckoffInstructionRepository.CreateAsync(instruction, cancellationToken).ConfigureAwait(false);
        }
        else
        {
            await unitOfWork.CheckoffInstructionRepository.UpdateAsync(instruction, cancellationToken).ConfigureAwait(false);
        }

        return AppResponses.Success(isRemoved ? "Instruction removed." : "Instruction saved.", true);
    }
}
