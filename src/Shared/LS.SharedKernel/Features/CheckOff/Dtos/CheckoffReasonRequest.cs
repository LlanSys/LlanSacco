namespace LS.SharedKernel.Features.CheckOff.Dtos;

/// <summary>Why a payment is reversed, or a reversal is rejected or withdrawn.</summary>
public sealed record CheckoffReasonRequest(string Reason);
