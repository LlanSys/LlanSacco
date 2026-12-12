namespace LS.SharedKernel.Features.Banking.GuarantorReservations.Events;

public sealed record GuarantorReservationOutcome(
    Guid TenantId, Guid OperationId, Guid LoanId, string Operation,
    bool Succeeded, string? Reason,
    IReadOnlyList<GuarantorReservationOutcomeItem> Items);
