namespace LS.SharedKernel.Features.Cutover.Dtos;

public record UploadOpeningBalanceBatchRequest
{
    public DateTimeOffset Cutoff { get; init; }
    public string MappingVersion { get; init; } = string.Empty;
    public string? Description { get; init; }
    public IReadOnlyList<OpeningBalanceRowInput> Rows { get; init; } = [];
}
