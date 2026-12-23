namespace LS.SharedKernel.Features.Accounting.Dtos;

/// <summary>What an approval did: posted the journal, or was recorded while the journal waits for more.</summary>
public sealed record JournalApprovalProgressResponse(bool Posted, int Approvals, int RequiredApprovals);
