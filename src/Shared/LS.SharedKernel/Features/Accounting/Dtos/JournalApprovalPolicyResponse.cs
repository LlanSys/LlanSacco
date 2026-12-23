using System.Collections.Generic;

namespace LS.SharedKernel.Features.Accounting.Dtos;

/// <summary>The approval policy with its history, the personal ceilings and who can approve journals.</summary>
/// <param name="CeilingLimit">The most a new ceiling may cover; null when the policy leaves no room for ceilings.</param>
/// <param name="Warnings">Bands that too few people can approve.</param>
public sealed record JournalApprovalPolicyResponse(
    JournalApprovalPolicyVersionResponse Current,
    IReadOnlyList<JournalApprovalPolicyVersionResponse> History,
    decimal? CeilingLimit,
    IReadOnlyList<ApproverCeilingResponse> Ceilings,
    IReadOnlyList<JournalApproverResponse> Approvers,
    IReadOnlyList<string> Warnings);
