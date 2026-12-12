namespace LS.SharedKernel.Features.Accounting.Dtos;

public sealed record PendingJournalLineResponse(
    string AccountCode,
    string AccountName,
    string? Description,
    decimal Debit,
    decimal Credit);
