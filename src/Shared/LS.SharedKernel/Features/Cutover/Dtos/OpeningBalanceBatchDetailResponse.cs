namespace LS.SharedKernel.Features.Cutover.Dtos;

public record OpeningBalanceBatchDetailResponse(
    OpeningBalanceBatchResponse Batch,
    OpeningBalanceControlReport? ControlReport,
    IReadOnlyList<OpeningBalanceRowResponse> Rows);
