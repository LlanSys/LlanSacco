using LS.Application.Contracts.Interfaces.Common;
using LS.Application.Features.Accounting.Contracts.Interfaces;
using LS.Domain.Features.Banking.Contracts;
using LS.Domain.Features.Banking.Savings;
using LS.Domain.Features.Banking.Savings.Enums;
using LS.Domain.Shared.Contracts.Common;
using LS.Domain.Shared.ValueObjects;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.Banking.Savings.Dtos;
using MediatR;

namespace LS.Application.Features.Banking.Savings.Commands;

/// <summary>Approves the exact amounts prepared. The approver must not be the preparer.</summary>
public sealed record ApproveSavingsInterestCommand(Guid RunId, ApproveSavingsInterestRequest Request)
    : IRequest<AppResponse<bool>>, INoCacheInvalidation;

internal sealed class ApproveSavingsInterestCommandHandler(
    IBankingUnitOfWork unitOfWork,
    IContextEventPublisher<IBankingUnitOfWork> publisher,
    ICurrentActorProvider actorProvider,
    ILedgerLocks ledgerLocks,
    TimeProvider timeProvider) : IRequestHandler<ApproveSavingsInterestCommand, AppResponse<bool>>
{
    public async Task<AppResponse<bool>> Handle(ApproveSavingsInterestCommand command, CancellationToken cancellationToken)
    {
        var run = await unitOfWork.SavingsInterestRunRepository.FindByIdAsync(command.RunId, cancellationToken).ConfigureAwait(false);

        if (run is null)
        {
            return AppResponses.NotFound<bool>("Interest not found.");
        }

        if (run.Status != SavingsInterestRunStatus.Prepared)
        {
            return AppResponses.Conflict<bool>("Only interest waiting for approval can be approved.");
        }

        var actor = actorProvider.ActorId;

        if (string.Equals(actor, run.PreparedBy, StringComparison.Ordinal))
        {
            return AppResponses.Failure<bool>(
                AppError.BusinessRule("Someone other than the person who prepared the interest must approve it."));
        }

        var product = await unitOfWork.SavingsProductRepository
            .FirstOrDefaultAsync(p => p.Id == run.SavingsProductId, cancellationToken)
            .ConfigureAwait(false);

        if (product is null)
        {
            return AppResponses.NotFound<bool>("Savings product not found.");
        }

        var settings = await unitOfWork.BankingSettingsRepository.GetOrDefaultAsync(cancellationToken).ConfigureAwait(false);
        var year = new FinancialYear(run.Year, settings.FinancialYearEndMonth);

        if (year.End <= await ledgerLocks.GetLockedThroughAsync(cancellationToken).ConfigureAwait(false))
        {
            return AppResponses.Failure<bool>(
                AppError.BusinessRule($"The {run.Year} financial year is locked. Reopen it before approving its interest."));
        }

        var firstDay = year.Start;
        var lastDay = year.End;
        var estimates = await unitOfWork.SavingsInterestAccrualRepository.ListAsync(
            q => q.Where(a => a.SavingsProductId == run.SavingsProductId && a.AccruedOn >= firstDay && a.AccruedOn <= lastDay)
                .Select(a => a.Amount),
            cancellationToken)
            .ConfigureAwait(false);

        run.Status = SavingsInterestRunStatus.Approved;
        run.ApprovedBy = actor;
        run.ApprovedAt = timeProvider.GetUtcNow();
        run.ApprovalReference = command.Request.ApprovalReference.Trim();
        await unitOfWork.SavingsInterestRunRepository.UpdateAsync(run, cancellationToken).ConfigureAwait(false);

        var difference = run.TotalInterest - estimates.Sum();

        if (difference != 0)
        {
            await publisher.PublishAsync(SavingsJournals.InterestAdjusted(run.TenantId, product, run, lastDay, difference), cancellationToken)
                .ConfigureAwait(false);
        }

        await unitOfWork.CompleteAsync(cancellationToken).ConfigureAwait(false);
        return AppResponses.Success("Interest approved.", true);
    }
}
