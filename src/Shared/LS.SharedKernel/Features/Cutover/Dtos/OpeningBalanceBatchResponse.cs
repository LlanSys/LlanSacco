namespace LS.SharedKernel.Features.Cutover.Dtos;

public record OpeningBalanceBatchResponse(
    Guid Id,
    DateTimeOffset Cutoff,
    string Status,
    string MappingVersion,
    string? Description,
    string PreparedBy,
    int RowCount,
    int ExceptionCount,
    int ControlDifferenceCount,
    DateTimeOffset? ValidatedAt,
    string? ApprovedBy,
    DateTimeOffset? ApprovedAt,
    string? RejectedBy,
    string? RejectionReason,
    DateTimeOffset CreatedAt);
