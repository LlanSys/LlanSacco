using System.Collections.Generic;

namespace LS.SharedKernel.Features.Accounting.Dtos;

/// <summary>A new version of the approval policy.</summary>
/// <param name="BasedOnVersion">The version it changes. Refused when someone else has saved a newer one.</param>
/// <param name="Bands">In rising order; the last one has no limit.</param>
public sealed record SaveJournalApprovalPolicyRequest(
    int BasedOnVersion,
    bool BranchScoped,
    IReadOnlyList<JournalApprovalBandDto> Bands,
    string Reason);
