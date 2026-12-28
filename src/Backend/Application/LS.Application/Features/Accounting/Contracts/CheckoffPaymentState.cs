namespace LS.Application.Features.Accounting.Contracts;

public enum CheckoffPaymentState
{
    Posted,

    /// <summary>Its reversal waits until Banking has changed the guarantors' savings.</summary>
    WaitingForBanking,
    Reversed
}
