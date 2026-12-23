namespace LS.SharedKernel.Features.Accounting.Dtos;

/// <summary>Someone who can approve journals now.</summary>
/// <param name="CanReceiveCeiling">False for senior approvers, whoever already has a ceiling, and the signed-in user.</param>
public sealed record JournalApproverResponse(string UserId, string Name, bool IsSenior, bool CanReceiveCeiling);
