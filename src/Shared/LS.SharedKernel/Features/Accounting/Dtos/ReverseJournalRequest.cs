using System;

namespace LS.SharedKernel.Features.Accounting.Dtos;

/// <summary>A reversal of a posted journal.</summary>
/// <param name="ReferenceNumber">The reversal's own reference.</param>
/// <param name="Reason">Why the journal is reversed; it becomes part of the reversal's description.</param>
/// <param name="TransactionDate">The day the reversal is dated; today in Kenya when left out.</param>
public sealed record ReverseJournalRequest(string ReferenceNumber, string Reason, DateOnly? TransactionDate = null);
