namespace LS.SharedKernel.Features.Banking.Reversals.Dtos;

/// <summary>A till that is open now, which reversed cash can go through.</summary>
public sealed record ReversalTillResponse(Guid Id, string Name, decimal Cash);
