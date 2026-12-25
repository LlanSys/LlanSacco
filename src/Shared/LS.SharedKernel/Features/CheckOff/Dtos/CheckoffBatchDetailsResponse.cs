namespace LS.SharedKernel.Features.CheckOff.Dtos;

/// <param name="CanRetry">Posting stopped before every line was posted, and can be started again.</param>
public sealed record CheckoffBatchDetailsResponse(CheckoffBatchResponse Batch, List<CheckoffStagingRowResponse> Rows, bool CanRetry);
