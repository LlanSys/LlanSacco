using LS.Domain.Features.Cutover.Contracts;
using LS.Domain.Features.Cutover.Entities;
using LS.Domain.Features.Cutover.Enums;
using LS.Domain.Shared.Contracts.Common;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.Cutover.Dtos;
using MediatR;
using LS.Application.Contracts.Interfaces.Common;

namespace LS.Application.Features.Cutover.OpeningBalances.Commands;

/// <summary>Stages an opening-balance batch exactly as uploaded. Nothing is validated against other contexts yet.</summary>
public sealed record UploadOpeningBalanceBatchCommand(UploadOpeningBalanceBatchRequest Request) : IRequest<AppResponse<Guid>>, INoCacheInvalidation;

internal sealed class UploadOpeningBalanceBatchCommandHandler(
    ICutoverUnitOfWork unitOfWork,
    ICurrentTenantProvider tenantProvider,
    ICurrentActorProvider actorProvider)
    : IRequestHandler<UploadOpeningBalanceBatchCommand, AppResponse<Guid>>
{
    internal static readonly OpeningBalanceBatchStatus[] BookOpened =
        [OpeningBalanceBatchStatus.Approved, OpeningBalanceBatchStatus.Posting, OpeningBalanceBatchStatus.Posted];

    public async Task<AppResponse<Guid>> Handle(UploadOpeningBalanceBatchCommand command, CancellationToken cancellationToken)
    {
        var tenantId = tenantProvider.TenantId;
        if (tenantId == Guid.Empty)
        {
            return AppResponses.Failure<Guid>(AppError.Forbidden("A tenant is required."));
        }

        // A tenant's book is opened once; after approval a new batch would duplicate the opening.
        var opened = await unitOfWork.OpeningBalanceBatchRepository.FirstOrDefaultAsync(
            b => b.TenantId == tenantId && BookOpened.Contains(b.Status), cancellationToken).ConfigureAwait(false);
        if (opened is not null)
        {
            return AppResponses.Conflict<Guid>("An opening-balance batch is already approved or posted for this tenant.");
        }

        var request = command.Request;
        var actor = actorProvider.ActorId;
        var batch = new OpeningBalanceBatch
        {
            TenantId = tenantId,
            Cutoff = request.Cutoff,
            MappingVersion = request.MappingVersion.Trim(),
            Description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim(),
            PreparedBy = actor,
            RowCount = request.Rows.Count,
            CreatedBy = actor
        };

        var number = 0;
        foreach (var input in request.Rows)
        {
            batch.Rows.Add(new OpeningBalanceRow
            {
                TenantId = tenantId,
                BatchId = batch.Id,
                RowNumber = ++number,
                SourceRowId = input.SourceRowId.Trim(),
                Kind = Enum.Parse<OpeningBalanceRowKind>(input.Kind, ignoreCase: true),
                MemberNumber = Clean(input.MemberNumber),
                ProductCode = Clean(input.ProductCode),
                AccountCode = Clean(input.AccountCode),
                Amount = input.Amount,
                AccruedInterest = input.AccruedInterest,
                NumberOfShares = input.NumberOfShares,
                LoanNumber = Clean(input.LoanNumber),
                OriginalPrincipal = input.OriginalPrincipal,
                InterestRate = input.InterestRate,
                OriginalTermMonths = input.OriginalTermMonths,
                RemainingTermMonths = input.RemainingTermMonths,
                DisbursementDate = input.DisbursementDate,
                NextDueDate = input.NextDueDate,
                MaturityDate = input.MaturityDate,
                InterestArrears = input.InterestArrears,
                Debit = input.Debit,
                Credit = input.Credit,
                CreatedBy = actor
            });
        }

        await unitOfWork.OpeningBalanceBatchRepository.CreateAsync(batch, cancellationToken).ConfigureAwait(false);
        await unitOfWork.CompleteAsync(cancellationToken).ConfigureAwait(false);
        return AppResponses.Success("Opening-balance batch staged. Run the dry run next.", batch.Id);
    }

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
