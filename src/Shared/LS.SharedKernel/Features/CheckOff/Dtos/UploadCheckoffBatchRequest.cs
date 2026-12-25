namespace LS.SharedKernel.Features.CheckOff.Dtos;

/// <param name="ReplacesBatchId">The batch this file corrects, which is cancelled. It must not have been posted.</param>
public sealed record UploadCheckoffBatchRequest(
    Guid EmployerId,
    string BatchReference,
    DateOnly ProcessingPeriod,
    IReadOnlyList<CheckoffRowRequest> Rows,
    Guid? ReplacesBatchId = null);
