namespace LS.SharedKernel.Features.CheckOff.Dtos;

/// <summary>The posted lines of a batch to reverse, and why.</summary>
public sealed record CheckoffReversalRequest(IReadOnlyList<Guid> RowIds, string Reason);
