namespace LS.SharedKernel.Features.CheckOff.Dtos;

/// <param name="Problem">Why the line cannot be reversed now, or null when it can.</param>
public sealed record CheckoffReversibleLineResponse(Guid RowId, decimal Amount, string? Problem);
