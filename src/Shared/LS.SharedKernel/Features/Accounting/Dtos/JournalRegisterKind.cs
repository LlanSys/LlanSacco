namespace LS.SharedKernel.Features.Accounting.Dtos;

/// <summary>Where a posted journal came from, as the register filters it. Each journal is exactly one of these.</summary>
public enum JournalRegisterKind
{
    /// <summary>Entered by staff. Those from before approvals existed have no approver and cannot be reversed.</summary>
    Manual = 1,

    /// <summary>Posted by the system for a transaction.</summary>
    System = 2,

    Opening = 3,

    /// <summary>Cancels another journal.</summary>
    Reversal = 4
}
