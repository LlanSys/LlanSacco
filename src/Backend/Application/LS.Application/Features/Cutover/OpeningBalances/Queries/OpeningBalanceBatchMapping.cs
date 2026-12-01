using LS.Domain.Features.Cutover.Entities;
using LS.SharedKernel.Features.Cutover.Dtos;

namespace LS.Application.Features.Cutover.OpeningBalances.Queries;

internal static class OpeningBalanceBatchMapping
{
    public static OpeningBalanceBatchResponse ToResponse(OpeningBalanceBatch b) => new(
        b.Id, b.Cutoff, b.Status.ToString(), b.MappingVersion, b.Description, b.PreparedBy, b.RowCount, b.ExceptionCount,
        b.ControlDifferenceCount, b.ValidatedAt, b.ApprovedBy, b.ApprovedAt, b.RejectedBy, b.RejectionReason, b.CreatedAt);
}
