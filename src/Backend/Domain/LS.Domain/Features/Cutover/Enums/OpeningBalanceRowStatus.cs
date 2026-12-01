namespace LS.Domain.Features.Cutover.Enums;

public enum OpeningBalanceRowStatus
{
    /// <summary>Uploaded, not yet checked.</summary>
    Pending,

    /// <summary>Passed the dry run; ready to post once the batch is approved.</summary>
    Validated,

    /// <summary>Failed the dry run; the reason is recorded and blocks approval.</summary>
    Exception,

    /// <summary>Written to its subledger (or included in the opening journal).</summary>
    Processed
}
