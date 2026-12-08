using LS.Application.Features.Accounting.Contracts.Interfaces;

namespace LS.Application.Features.Loans;

/// <summary>The loan events that may still be in the dead-letter queue from before Loans published journal requests.</summary>
public sealed class LoanLedgerEvents : ILedgerEventReissuer
{
    public const string Disbursed = "LoanDisbursedIntegrationEvent";
    public const string Repaid = "LoanRepaymentIntegrationEvent";
    public const string Recovered = "GuarantorRecoveryCompletedIntegrationEvent";

    public bool CanReissue(string eventType) => eventType is Disbursed or Repaid or Recovered;
}
