namespace LS.SharedKernel.Features.Banking.Dividends.Dtos;

/// <param name="RequirementsConfirmed">
/// The accounts are audited, the transfer to reserves is made, and the SACCO meets its capital requirements.
/// </param>
public sealed record ApproveDividendRequest(string ApprovalReference, bool RequirementsConfirmed);
