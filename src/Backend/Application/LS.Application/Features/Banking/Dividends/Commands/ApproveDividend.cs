using LS.Application.Contracts.Interfaces.Common;
using LS.Application.Features.Accounting.Contracts.Interfaces;
using LS.Domain.Features.Banking.Contracts;
using LS.Domain.Features.Banking.Dividends.Enums;
using LS.Domain.Shared.Contracts.Common;
using LS.Domain.Shared.ValueObjects;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.Banking.Dividends.Dtos;
using MediatR;

namespace LS.Application.Features.Banking.Dividends.Commands;

/// <summary>Approves the exact amounts prepared, which the SACCO then owes to members. The approver must not be the preparer.</summary>
public sealed record ApproveDividendCommand(Guid RunId, ApproveDividendRequest Request) : IRequest<AppResponse<bool>>, INoCacheInvalidation;

internal sealed class ApproveDividendCommandHandler(
    IBankingUnitOfWork unitOfWork,
    IContextEventPublisher<IBankingUnitOfWork> publisher,
    ICurrentActorProvider actorProvider,
    ILedgerLocks ledgerLocks,
    DividendRules dividendRules,
    TimeProvider timeProvider) : IRequestHandler<ApproveDividendCommand, AppResponse<bool>>
{
    public async Task<AppResponse<bool>> Handle(ApproveDividendCommand command, CancellationToken cancellationToken)
    {
        var run = await unitOfWork.DividendRunRepository.FindByIdAsync(command.RunId, cancellationToken).ConfigureAwait(false);

        if (run is null)
        {
            return AppResponses.NotFound<bool>("Dividend not found.");
        }

        if (run.Status != DividendRunStatus.Prepared)
        {
            return AppResponses.Conflict<bool>("Only a dividend waiting for approval can be approved.");
        }

        var actor = actorProvider.ActorId;

        if (string.Equals(actor, run.PreparedBy, StringComparison.Ordinal))
        {
            return AppResponses.Failure<bool>(
                AppError.BusinessRule("Someone other than the person who prepared the dividend must approve it."));
        }

        var settings = await unitOfWork.BankingSettingsRepository.GetOrDefaultAsync(cancellationToken).ConfigureAwait(false);
        var year = new FinancialYear(run.Year, settings.FinancialYearEndMonth);

        // Until the year is locked its surplus can still change.
        if (await ledgerLocks.GetLockedThroughAsync(cancellationToken).ConfigureAwait(false) is not { } lockedThrough || lockedThrough < year.End)
        {
            return AppResponses.Failure<bool>(
                AppError.BusinessRule($"Lock the {run.Year} financial year before approving its dividend."));
        }

        var requirements = await dividendRules.GetAsync(year, settings, run.TotalDividend, cancellationToken).ConfigureAwait(false);

        if (requirements.CheckApproval(run.TotalDividend) is { } problem)
        {
            return AppResponses.Failure<bool>(problem);
        }

        var now = timeProvider.GetUtcNow();
        run.Status = DividendRunStatus.Approved;
        run.ApprovedBy = actor;
        run.ApprovedAt = now;
        run.ApprovalReference = command.Request.ApprovalReference.Trim();
        await unitOfWork.DividendRunRepository.UpdateAsync(run, cancellationToken).ConfigureAwait(false);
        await publisher.PublishAsync(DividendJournals.Approved(run, now), cancellationToken).ConfigureAwait(false);
        await unitOfWork.CompleteAsync(cancellationToken).ConfigureAwait(false);
        return AppResponses.Success("Dividend approved.", true);
    }
}
