using System;
using System.Collections.Generic;

namespace LS.SharedKernel.Features.Accounting.Dtos;

/// <summary>One version of the journal approval policy.</summary>
/// <param name="Version">0 in a new workspace whose starting policy has not been saved yet.</param>
public sealed record JournalApprovalPolicyVersionResponse(
    int Version,
    DateTimeOffset EffectiveFrom,
    string Reason,
    string ChangedBy,
    bool BranchScoped,
    IReadOnlyList<JournalApprovalBandDto> Bands);
