namespace LS.Domain.Features.CheckOff.Enums;

public enum CheckoffReversalLineStatus
{
    /// <summary>Nothing has been moved back yet.</summary>
    Requested,

    /// <summary>A loan part waits until Banking has changed the guarantors' savings.</summary>
    WaitingForBanking,
    Reversed,

    /// <summary>One part was refused after others were reversed. The rest can be tried again.</summary>
    PartlyReversed,

    /// <summary>Nothing changed, and it can be asked for again.</summary>
    Refused,

    /// <summary>The request was rejected or withdrawn.</summary>
    Dropped
}
