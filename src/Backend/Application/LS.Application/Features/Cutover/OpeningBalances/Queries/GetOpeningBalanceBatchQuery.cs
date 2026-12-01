using LS.Application.Contracts.Interfaces.Common;
using LS.Domain.Features.Cutover.Contracts;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.Cutover.Dtos;
using MediatR;
using System.Text.Json;

namespace LS.Application.Features.Cutover.OpeningBalances.Queries;

public sealed record GetOpeningBalanceBatchQuery(Guid BatchId) : IRequest<AppResponse<OpeningBalanceBatchDetailResponse>>, IUncachedQuery
{
    string IUncachedQuery.CacheBypassReason => "Cutover batches change status during the dry run, approval and posting.";
}

internal sealed class GetOpeningBalanceBatchQueryHandler(ICutoverUnitOfWork unitOfWork)
    : IRequestHandler<GetOpeningBalanceBatchQuery, AppResponse<OpeningBalanceBatchDetailResponse>>
{
    public async Task<AppResponse<OpeningBalanceBatchDetailResponse>> Handle(GetOpeningBalanceBatchQuery request, CancellationToken cancellationToken)
    {
        var batch = await unitOfWork.OpeningBalanceBatchRepository.FindByIdAsync(request.BatchId, cancellationToken).ConfigureAwait(false);
        if (batch is null)
        {
            return AppResponses.NotFound<OpeningBalanceBatchDetailResponse>("Opening-balance batch not found.");
        }

        var rows = await unitOfWork.OpeningBalanceRowRepository.ListAsync(
            q => q.Where(r => r.BatchId == batch.Id).OrderBy(r => r.RowNumber).Select(r => new OpeningBalanceRowResponse(
                r.Id, r.RowNumber, r.SourceRowId, r.Kind.ToString(), r.MemberNumber, r.ProductCode, r.AccountCode, r.LoanNumber,
                r.Amount, r.Debit, r.Credit, r.Status.ToString(), r.ExceptionReason)),
            cancellationToken).ConfigureAwait(false);

        var report = batch.ControlReport is null ? null : JsonSerializer.Deserialize<OpeningBalanceControlReport>(batch.ControlReport);
        return AppResponses.Success(new OpeningBalanceBatchDetailResponse(OpeningBalanceBatchMapping.ToResponse(batch), report, rows));
    }
}
