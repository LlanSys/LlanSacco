using LS.Application.Features.Accounting.Queries;
using LS.Application.Features.Accounting.Queries.GetLedgerAccountMappings;
using LS.Application.Features.Banking.Deposits.Queries;
using LS.Application.Features.Banking.Savings.Queries;
using LS.Application.Features.Banking.Shares.Queries;
using LS.Application.Features.Cutover.OpeningBalances.Services;
using LS.Application.Features.Loans.LoanProducts.Queries;
using LS.Application.Features.Membership.Queries;
using LS.Domain.Features.Accounting.Entities;
using LS.Domain.Features.Cutover.Contracts;
using LS.Domain.Features.Cutover.Enums;
using LS.SharedKernel.Dtos.Common;
using MediatR;
using System.Text.Json;
using LS.Application.Contracts.Interfaces.Common;

namespace LS.Application.Features.Cutover.OpeningBalances.Commands;

/// <summary>
/// The dry run. Resolves every row through the owning contexts' own queries, records per-row exceptions and the
/// control comparison, and fingerprints the batch. It can be repeated; it writes nothing to any ledger.
/// </summary>
public sealed record ValidateOpeningBalanceBatchCommand(Guid BatchId) : IRequest<AppResponse<bool>>, INoCacheInvalidation;

internal sealed class ValidateOpeningBalanceBatchCommandHandler(ICutoverUnitOfWork unitOfWork, ISender sender)
    : IRequestHandler<ValidateOpeningBalanceBatchCommand, AppResponse<bool>>
{
    public async Task<AppResponse<bool>> Handle(ValidateOpeningBalanceBatchCommand command, CancellationToken cancellationToken)
    {
        var batch = await unitOfWork.OpeningBalanceBatchRepository.FindByIdAsync(command.BatchId, cancellationToken).ConfigureAwait(false);
        if (batch is null)
        {
            return AppResponses.NotFound<bool>("Opening-balance batch not found.");
        }

        if (batch.Status is not (OpeningBalanceBatchStatus.Staged or OpeningBalanceBatchStatus.Validated))
        {
            return AppResponses.Conflict<bool>($"A {batch.Status} batch cannot be validated again.");
        }

        var lookups = await LoadLookupsAsync(cancellationToken).ConfigureAwait(false);
        if (!lookups.IsSuccess)
        {
            return AppResponses.Failure<bool>(lookups.Error!);
        }

        var rows = await unitOfWork.OpeningBalanceRowRepository
            .ListAsync(q => q.Where(r => r.BatchId == batch.Id).OrderBy(r => r.RowNumber), cancellationToken).ConfigureAwait(false);
        var result = OpeningBalanceDryRun.Run(batch, rows, lookups.Data!);

        batch.Status = OpeningBalanceBatchStatus.Validated;
        batch.ValidatedAt = DateTimeOffset.UtcNow;
        batch.ExceptionCount = result.ExceptionCount;
        batch.ControlDifferenceCount = result.ControlDifferenceCount;
        batch.ControlReport = JsonSerializer.Serialize(result.Report);
        batch.ContentHash = OpeningBalanceContentHash.Compute(batch, rows);

        foreach (var row in rows)
        {
            await unitOfWork.OpeningBalanceRowRepository.UpdateAsync(row, cancellationToken).ConfigureAwait(false);
        }

        await unitOfWork.OpeningBalanceBatchRepository.UpdateAsync(batch, cancellationToken).ConfigureAwait(false);
        await unitOfWork.CompleteAsync(cancellationToken).ConfigureAwait(false);

        return AppResponses.Success(
            result.ExceptionCount == 0 && result.ControlDifferenceCount == 0
                ? "Dry run passed. The batch is ready for approval."
                : $"Dry run found {result.ExceptionCount} row exceptions and {result.ControlDifferenceCount} control differences.",
            result.ExceptionCount == 0 && result.ControlDifferenceCount == 0);
    }

    private async Task<AppResponse<OpeningBalanceLookups>> LoadLookupsAsync(CancellationToken cancellationToken)
    {
        var members = await sender.Send(new GetMembersQuery(), cancellationToken).ConfigureAwait(false);
        var savings = await sender.Send(new GetSavingsProductsQuery(OnlyActive: false), cancellationToken).ConfigureAwait(false);
        var shares = await sender.Send(new GetShareProductsQuery(IncludeInactive: true), cancellationToken).ConfigureAwait(false);
        var deposits = await sender.Send(new GetDepositProductsQuery(), cancellationToken).ConfigureAwait(false);
        var loans = await sender.Send(new GetLoanProductsQuery(), cancellationToken).ConfigureAwait(false);
        var accounts = await sender.Send(new GetAccountsQuery(), cancellationToken).ConfigureAwait(false);
        var mappings = await sender.Send(new GetLedgerAccountMappingsQuery(), cancellationToken).ConfigureAwait(false);

        if (!members.IsSuccess || !savings.IsSuccess || !shares.IsSuccess || !deposits.IsSuccess
            || !loans.IsSuccess || !accounts.IsSuccess || !mappings.IsSuccess)
        {
            return AppResponses.Failure<OpeningBalanceLookups>("Reference data for the dry run could not be loaded.");
        }

        var products = new Dictionary<(OpeningBalanceRowKind, string), Guid>();
        foreach (var p in savings.Data!) products[(OpeningBalanceRowKind.Savings, p.Code.ToUpperInvariant())] = p.Id;
        foreach (var p in shares.Data!) products[(OpeningBalanceRowKind.Shares, p.Code.ToUpperInvariant())] = p.Id;
        foreach (var p in deposits.Data!) products[(OpeningBalanceRowKind.Deposit, p.Code.ToUpperInvariant())] = p.Id;
        foreach (var p in loans.Data!) products[(OpeningBalanceRowKind.Loan, p.ProductCode.ToUpperInvariant())] = p.Id;

        return AppResponses.Success(new OpeningBalanceLookups(
            members.Data!.ToDictionary(m => m.MemberNumber, m => new OpeningBalanceMember(m.Id, m.Status), StringComparer.OrdinalIgnoreCase),
            products,
            accounts.Data!.ToDictionary(a => a.AccountCode, a => new OpeningBalanceGlAccount(a.Id, a.AccountCode, a.AccountName, a.AccountType, a.IsActive), StringComparer.OrdinalIgnoreCase),
            mappings.Data!
                .Where(m => m.Subject != LedgerAccountSubjects.DefaultPaymentChannel)
                .ToDictionary(m => (m.Subject, m.SubjectId), m => m.ControlGlAccountId)));
    }
}
