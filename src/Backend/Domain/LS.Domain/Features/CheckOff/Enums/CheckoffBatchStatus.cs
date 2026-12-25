namespace LS.Domain.Features.CheckOff.Enums;

public enum CheckoffBatchStatus
{
    Staged,
    Validating,
    Validated,
    Posting,
    Posted,
    Failed,

    /// <summary>Given up before it was posted, or replaced by a corrected file.</summary>
    Cancelled
}
