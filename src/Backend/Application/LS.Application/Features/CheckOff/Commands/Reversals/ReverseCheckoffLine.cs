using LS.Application.Contracts.Interfaces.Common;
using LS.Application.Features.Accounting.Contracts;
using LS.Application.Features.Banking.Reversals.Commands;
using LS.Application.Features.CheckOff.Services;
using LS.Application.Features.Loans.Reversals.Commands;
using LS.Domain.Features.CheckOff.Contracts;
using LS.Domain.Features.CheckOff.Entities;
using LS.Domain.Features.CheckOff.Enums;
using LS.SharedKernel.Dtos.Common;
using MediatR;

namespace LS.Application.Features.CheckOff.Commands.Reversals;

/// <summary>
/// Reverses one line of an approved request. Every part is checked before anything moves. A part that is reversed already is
/// never reversed again, so sending this again only finishes what is left.
/// </summary>
/// <param name="Refusal">Why Banking refused the loan part the line waited for, or null.</param>
public sealed record ReverseCheckoffLineCommand(Guid LineId, string? Refusal = null) : IRequest<AppResponse<bool>>, INoCacheInvalidation;

internal sealed class ReverseCheckoffLineCommandHandler(
    ICheckOffUnitOfWork unitOfWork,
    CheckoffReversalChecks checks,
    IBackgroundRequestSender sender) : IRequestHandler<ReverseCheckoffLineCommand, AppResponse<bool>>
{
    public async Task<AppResponse<bool>> Handle(ReverseCheckoffLineCommand command, CancellationToken cancellationToken)
    {
        await unitOfWork.ExecuteInTransactionWithRetryAsync(
            () => EndPostingAsync(command.LineId, cancellationToken), cancellationToken: cancellationToken)
            .ConfigureAwait(false);

        await unitOfWork.ExecuteInTransactionWithRetryAsync(
            () => ReverseAsync(command, cancellationToken), cancellationToken: cancellationToken)
            .ConfigureAwait(false);

        return AppResponses.Success("Line handled.", true);
    }

    /// <summary>
    /// A line that was posted only partly could still be retried. It is ended before its money moves back, so that nobody
    /// posts it again meanwhile.
    /// </summary>
    private async Task<bool> EndPostingAsync(Guid lineId, CancellationToken cancellationToken)
    {
        if (await FindAsync(lineId, cancellationToken).ConfigureAwait(false) is not var (line, row) || row.Status != CheckoffRowStatus.Validated)
        {
            return false;
        }

        var parts = (await checks.FindPartsAsync([row], cancellationToken).ConfigureAwait(false))[row.Id];

        if (FindProblem(line, row, parts) is { } problem)
        {
            await FinishAsync(line, row, parts.Reversed, problem, cancellationToken).ConfigureAwait(false);
            return false;
        }

        var batch = await unitOfWork.CheckoffBatchRepository
            .FirstOrDefaultAsync(b => b.Id == row.CheckoffBatchId, cancellationToken)
            .ConfigureAwait(false)
            ?? throw new InvalidOperationException("The line has no batch.");

        await CheckoffLineEnding.EndAsync(unitOfWork, batch, row, cancellationToken).ConfigureAwait(false);
        return true;
    }

    private async Task<bool> ReverseAsync(ReverseCheckoffLineCommand command, CancellationToken cancellationToken)
    {
        if (await FindAsync(command.LineId, cancellationToken).ConfigureAwait(false) is not var (line, row))
        {
            return false;
        }

        var parts = (await checks.FindPartsAsync([row], cancellationToken).ConfigureAwait(false))[row.Id];
        var reversed = parts.Reversed;

        if (parts.IsWaitingForBanking)
        {
            await WaitAsync(line, row, reversed, cancellationToken).ConfigureAwait(false);
            return true;
        }

        if (parts.Remaining.Count > 0 && (command.Refusal ?? FindProblem(line, row, parts)) is { } problem)
        {
            await FinishAsync(line, row, reversed, problem, cancellationToken).ConfigureAwait(false);
            return true;
        }

        var reversal = await unitOfWork.CheckoffReversalRepository
            .FirstOrDefaultAsync(r => r.Id == line.CheckoffReversalId, cancellationToken)
            .ConfigureAwait(false)
            ?? throw new InvalidOperationException("The line has no request.");

        foreach (var part in parts.Remaining)
        {
            var response = await SendAsync(part, reversal, cancellationToken).ConfigureAwait(false);

            if (!response.IsSuccess)
            {
                var reason = response.Error?.Message ?? "The reversal was refused.";
                await FinishAsync(line, row, reversed, $"{part.Title}: {reason}", cancellationToken).ConfigureAwait(false);
                return true;
            }

            if (response.Data == CheckoffPaymentState.WaitingForBanking)
            {
                // Banking's answer sends this command again, for the parts that are left.
                await WaitAsync(line, row, reversed, cancellationToken).ConfigureAwait(false);
                return true;
            }

            reversed += part.Check.Amount;
        }

        await FinishAsync(line, row, reversed, null, cancellationToken).ConfigureAwait(false);
        return true;
    }

    private async Task<AppResponse<CheckoffPaymentState>> SendAsync(CheckoffPart part, CheckoffReversal reversal, CancellationToken cancellationToken)
    {
        if (part.IsLoan)
        {
            return await sender
                .SendAsync(new ReverseCheckoffRepaymentCommand(part.Reference, reversal.Reason, reversal.CreatedBy), cancellationToken)
                .ConfigureAwait(false);
        }

        var response = await sender
            .SendAsync(new ReverseCheckoffDepositCommand(part.Reference, reversal.Reason), cancellationToken)
            .ConfigureAwait(false);

        return response.IsSuccess
            ? AppResponses.Success(CheckoffPaymentState.Reversed)
            : AppResponses.Failure<CheckoffPaymentState>(response.Error!);
    }

    /// <summary>The line with what it reverses, or null once it has an outcome.</summary>
    private async Task<(CheckoffReversalLine Line, CheckoffStagingRow Row)?> FindAsync(Guid lineId, CancellationToken cancellationToken)
    {
        var line = await unitOfWork.CheckoffReversalLineRepository
            .FirstOrDefaultAsync(l => l.Id == lineId, cancellationToken)
            .ConfigureAwait(false)
            ?? throw new InvalidOperationException("The reversal line was not found.");

        if (!line.IsUnfinished)
        {
            return null;
        }

        return (
            line,
            await unitOfWork.CheckoffStagingRowRepository
                .FirstOrDefaultAsync(r => r.Id == line.CheckoffStagingRowId, cancellationToken)
                .ConfigureAwait(false)
                ?? throw new InvalidOperationException("The reversed line was not found."));
    }

    private static string? FindProblem(CheckoffReversalLine line, CheckoffStagingRow row, CheckoffLineParts parts) =>
        row.PostedAmount != line.Amount
            ? "More of this line was posted after the reversal was asked for. Ask for it again."
            : CheckoffReversalChecks.FindProblem(row, parts);

    private Task WaitAsync(CheckoffReversalLine line, CheckoffStagingRow row, decimal reversed, CancellationToken cancellationToken)
    {
        line.WaitForBanking(reversed);
        return SaveAsync(line, row, reversed, cancellationToken);
    }

    private Task FinishAsync(CheckoffReversalLine line, CheckoffStagingRow row, decimal reversed, string? problem, CancellationToken cancellationToken)
    {
        line.Finish(reversed, problem);
        return SaveAsync(line, row, reversed, cancellationToken);
    }

    private async Task SaveAsync(CheckoffReversalLine line, CheckoffStagingRow row, decimal reversed, CancellationToken cancellationToken)
    {
        await unitOfWork.CheckoffReversalLineRepository.UpdateAsync(line, cancellationToken).ConfigureAwait(false);

        if (row.ReversedAmount != reversed)
        {
            row.ReversedAmount = reversed;
            await unitOfWork.CheckoffStagingRowRepository.UpdateAsync(row, cancellationToken).ConfigureAwait(false);
        }
    }
}
