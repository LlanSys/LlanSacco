namespace LS.Domain.Features.Cutover.Enums;

/// <summary>Lifecycle of an opening-balance batch: staged rows, a dry run, maker-checker approval, then posting.</summary>
public enum OpeningBalanceBatchStatus
{
    /// <summary>Rows uploaded; nothing validated or written to any ledger.</summary>
    Staged,

    /// <summary>Dry run complete. Exceptions and control differences are recorded; nothing is written to any ledger.</summary>
    Validated,

    /// <summary>A second person approved the exact dry-run result (content hash and control totals).</summary>
    Approved,

    /// <summary>Rows are being written to the subledgers; restartable.</summary>
    Posting,

    /// <summary>All rows and the opening journal are posted, and the reconciliation report is stored.</summary>
    Posted,

    /// <summary>Rejected before posting; a new batch may be prepared for the same cutoff.</summary>
    Rejected
}
