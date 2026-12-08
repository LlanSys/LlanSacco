using LS.Application.Features.Accounting.IntegrationEvents;

namespace LS.Application.Features.Banking.Ledger;

public sealed record PastTransaction(string Kind, decimal Amount, JournalPostingRequestedIntegrationEvent Journal);
