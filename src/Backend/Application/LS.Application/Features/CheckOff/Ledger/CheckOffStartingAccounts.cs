using LS.Application.Features.Accounting.Contracts;
using LS.Application.Features.Accounting.Contracts.Interfaces;
using LS.Domain.Features.Accounting;
using LS.Domain.Features.Accounting.Enums;

namespace LS.Application.Features.CheckOff.Ledger;

public sealed class CheckOffStartingAccounts : IStartingAccounts
{
    public const string EmployerReceivable = CheckoffPayments.ReceivableAccount;

    public IReadOnlyList<StandardAccount> Accounts { get; } =
    [
        new(EmployerReceivable, "Checkoff Owed by Employers", AccountType.Asset, "Deducted from salaries and not yet paid over", IsAddedLater: true)
    ];
}
