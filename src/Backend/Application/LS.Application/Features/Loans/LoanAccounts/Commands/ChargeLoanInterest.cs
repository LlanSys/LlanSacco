using LS.Application.Contracts.Interfaces.Common;
using LS.Domain.Features.Loans.Contracts;
using LS.Domain.Features.Loans.Entities;
using LS.Domain.Shared.Contracts.Common;
using LS.Domain.Shared.ValueObjects;
using LS.SharedKernel.Dtos.Common;
using MediatR;
using Microsoft.Extensions.Logging;

namespace LS.Application.Features.Loans.LoanAccounts.Commands;

/// <summary>Charges the instalments that have fallen due in this workspace, including any from days this did not run.</summary>
/// <returns>How many loans were charged.</returns>
// No cache invalidation: the reads that show a loan's balance are not cached.
public sealed record ChargeLoanInterestCommand : IRequest<AppResponse<int>>, INoCacheInvalidation;

internal sealed partial class ChargeLoanInterestCommandHandler(
    ILoansUnitOfWork unitOfWork,
    LoanAccountWriter accounts,
    ICurrentTenantProvider tenantProvider,
    TimeProvider clock,
    ILogger<ChargeLoanInterestCommandHandler> logger) : IRequestHandler<ChargeLoanInterestCommand, AppResponse<int>>
{
    public async Task<AppResponse<int>> Handle(ChargeLoanInterestCommand request, CancellationToken cancellationToken)
    {
        var tenantId = tenantProvider.TenantId;

        if (tenantId == Guid.Empty)
        {
            return AppResponses.Failure<int>(AppError.Forbidden("A tenant is required."));
        }

        var today = KenyaTime.DateOf(clock.GetUtcNow());
        var loans = await LoanAccountReader.ListUnchargedAsync(unitOfWork, tenantId, today, cancellationToken).ConfigureAwait(false);
        var charged = 0;
        var failures = new List<Exception>();

        foreach (var loanId in loans)
        {
            cancellationToken.ThrowIfCancellationRequested();

            try
            {
                charged += await ChargeAsync(loanId, cancellationToken).ConfigureAwait(false) ? 1 : 0;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // One loan must not stop the others.
                LogFailed(logger, loanId, ex);
                failures.Add(ex);
            }
        }

        LogCompleted(logger, charged);

        if (failures.Count > 0)
        {
            throw new AggregateException("Some loans could not be charged. The rest were.", failures);
        }

        return AppResponses.Success(charged);
    }

    private Task<bool> ChargeAsync(Guid loanId, CancellationToken cancellationToken) =>
        unitOfWork.ExecuteInTransactionWithRetryAsync(
            async () =>
            {
                var loan = await unitOfWork.LoanApplicationRepository.FindByIdAsync(loanId, cancellationToken).ConfigureAwait(false);

                // While a reversal waits for Banking, nothing else changes the loan. It is charged once Banking has answered.
                if (loan is null || loan.PendingReversalId is not null)
                {
                    return false;
                }

                return await ChargeAsync(loan, cancellationToken).ConfigureAwait(false);
            },
            cancellationToken: cancellationToken);

    private async Task<bool> ChargeAsync(LoanApplication loan, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        var account = await accounts.OpenAsync(loan, now, cancellationToken).ConfigureAwait(false);

        if (account.Charged.Count == 0)
        {
            return false;
        }

        await accounts.SaveAsync(loan, account, ICurrentActorProvider.SystemActor, now, cancellationToken).ConfigureAwait(false);
        await unitOfWork.LoanApplicationRepository.UpdateAsync(loan, cancellationToken).ConfigureAwait(false);
        return true;
    }

    [LoggerMessage(EventId = 6200, Level = LogLevel.Information, Message = "Loan interest charged on {LoanCount} loans")]
    private static partial void LogCompleted(ILogger logger, int loanCount);

    [LoggerMessage(EventId = 6201, Level = LogLevel.Error, Message = "Loan {LoanId} could not be charged")]
    private static partial void LogFailed(ILogger logger, Guid loanId, Exception exception);
}
