namespace LS.SharedKernel.Features.Banking.GuarantorReservations.Events;

public sealed record GuarantorReservationOutcome(
    Guid TenantId, Guid OperationId, Guid LoanId, string Operation,
    bool Succeeded, string? Reason,
    IReadOnlyList<GuarantorReservationOutcomeItem> Items)
{
    /// <summary>What could not be held again because the guarantors have since used it.</summary>
    public decimal Shortfall { get; init; }
}
