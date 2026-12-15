using System;

namespace LS.SharedKernel.Features.Accounting.Dtos;

/// <summary>One line of a journal entered by staff, as its reviewer or preparer sees it.</summary>
public sealed record JournalLineResponse(
    Guid AccountId,
    string AccountCode,
    string AccountName,
    string? Description,
    decimal Debit,
    decimal Credit,
    Guid? BranchId = null,
    string? BranchName = null);
