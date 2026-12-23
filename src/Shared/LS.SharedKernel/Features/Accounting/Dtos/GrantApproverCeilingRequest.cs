namespace LS.SharedKernel.Features.Accounting.Dtos;

/// <summary>Lets a standard approver count as senior for journals up to an amount.</summary>
public sealed record GrantApproverCeilingRequest(string UserId, decimal MaxAmount, string Reason);
