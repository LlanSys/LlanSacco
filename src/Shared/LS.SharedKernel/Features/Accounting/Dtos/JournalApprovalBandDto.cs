namespace LS.SharedKernel.Features.Accounting.Dtos;

/// <summary>What a journal needs when its total is above the band before and at most <paramref name="UpTo"/>.</summary>
/// <param name="UpTo">Null for the top band, which has no limit.</param>
public sealed record JournalApprovalBandDto(decimal? UpTo, int RequiredApprovals, int RequiredSeniorApprovals);
