namespace LS.SharedKernel.Features.Cutover.Dtos;

public record RejectOpeningBalanceBatchRequest
{
    public string Reason { get; init; } = string.Empty;
}
