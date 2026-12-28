namespace LS.Application.Features.CheckOff.IntegrationEvents;

/// <summary>An approved reversal is to be carried out, or tried again.</summary>
public sealed record CheckoffReversalStarted(Guid TenantId, Guid ReversalId, string ActorId);
