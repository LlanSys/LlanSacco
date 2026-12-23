using System;

namespace LS.SharedKernel.Features.Accounting.Dtos;

/// <summary>One person's approval of a journal.</summary>
public sealed record JournalApprovalResponse(string ApprovedBy, DateTimeOffset ApprovedAt, bool CountedAsSenior);
