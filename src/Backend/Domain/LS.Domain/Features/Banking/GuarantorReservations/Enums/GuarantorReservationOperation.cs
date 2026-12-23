namespace LS.Domain.Features.Banking.GuarantorReservations.Enums;

public enum GuarantorReservationOperation
{
    Reserve = 1,
    Commit = 2,
    Release = 3,
    Expire = 4,
    Recover = 5,
    AdoptLegacy = 6,

    /// <summary>The loan's disbursement is reversed, so its committed holds wait for a new one until they expire.</summary>
    Uncommit = 7,

    /// <summary>The loan is owed again after it closed, so its released guarantees are held again.</summary>
    Reinstate = 8,

    /// <summary>Returns what one recovery took, and holds it again.</summary>
    ReverseRecovery = 9
}
