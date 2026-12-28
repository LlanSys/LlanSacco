namespace LS.Domain.Features.CheckOff.Enums;

public enum CheckoffReversalStatus
{
    Pending,

    /// <summary>Approved, and its lines are being reversed one by one.</summary>
    Reversing,

    /// <summary>Every line has an outcome of its own: reversed, partly reversed or refused.</summary>
    Completed,
    Rejected,
    Withdrawn
}
