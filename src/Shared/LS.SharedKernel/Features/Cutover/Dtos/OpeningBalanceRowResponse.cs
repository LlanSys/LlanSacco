namespace LS.SharedKernel.Features.Cutover.Dtos;

public record OpeningBalanceRowResponse(
    Guid Id,
    int RowNumber,
    string SourceRowId,
    string Kind,
    string? MemberNumber,
    string? ProductCode,
    string? AccountCode,
    string? LoanNumber,
    decimal? Amount,
    decimal? Debit,
    decimal? Credit,
    string Status,
    string? ExceptionReason);
