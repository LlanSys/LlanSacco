using LS.Application.Features.Accounting.Contracts.Interfaces;
using LS.Application.Features.Accounting.IntegrationEvents;
using LS.Application.Features.Banking.Ledger;
using LS.Domain.Features.Accounting;
using LS.Domain.Features.Accounting.Entities;
using LS.Domain.Features.Banking.Shares.Entities;

namespace LS.Application.Features.Banking.Shares;

/// <summary>
/// The double entries for share movements. Shares are members' ownership of the SACCO, so a purchase raises cash and share
/// capital together. A transfer between members leaves total share capital unchanged and posts nothing.
/// </summary>
internal static class ShareJournals
{
    public static string Reference(ShareTransaction purchase) => $"SHR-PUR-{purchase.Id:N}";

    public static JournalPostingRequestedIntegrationEvent Purchase(
        Guid tenantId, ShareProduct product, ShareTransaction purchase, LedgerSubjectKey? receivedFrom = null) =>
        new(
            tenantId,
            purchase.Id,
            Reference(purchase),
            $"Share purchase: {product.Name}",
            [
                new JournalPostingLine(
                    receivedFrom?.Subject ?? LedgerAccountSubjects.DefaultPaymentChannel,
                    receivedFrom?.SubjectId ?? Guid.Empty,
                    receivedFrom?.StandardAccountCode ?? StandardChartOfAccounts.Bank,
                    purchase.TotalAmount,
                    0,
                    receivedFrom is null ? "Payment for shares received" : "Deducted for shares"),
                new JournalPostingLine(
                    BankingLedgerSubjects.ShareProduct,
                    product.Id,
                    BankingStartingAccounts.ShareCapital,
                    0,
                    purchase.TotalAmount,
                    "Added to share capital")
            ],
            BankingLedgerSubjects.ModuleKey)
        { OccurredAt = purchase.TransactionDate };
}
