namespace LS.SharedKernel.Features.Banking.GuarantorReservations.Events;

/// <param name="RequiredCoverage">What the holds must cover to commit; for ReverseRecovery, what the recovery took.</param>
public sealed record GuarantorReservationInstruction(
    Guid TenantId, Guid OperationId, Guid LoanId, string Operation,
    IReadOnlyList<GuarantorReservationItem> Items, string RequestedBy,
    decimal RequiredCoverage = 0, bool ReleaseCommitted = false,
    string? ApprovedBy = null, string? EvidenceReference = null)
{
    public int FormatVersion { get; init; } = 1;

    /// <summary>For ReverseRecovery, the operation that took the savings.</summary>
    public Guid? ReversesOperationId { get; init; }
}
