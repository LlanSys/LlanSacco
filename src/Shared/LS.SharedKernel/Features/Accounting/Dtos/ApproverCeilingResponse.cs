using System;

namespace LS.SharedKernel.Features.Accounting.Dtos;

/// <summary>A personal ceiling, in effect or revoked.</summary>
public sealed record ApproverCeilingResponse(
    Guid Id,
    string Approver,
    decimal MaxAmount,
    string Reason,
    string GrantedBy,
    DateTimeOffset GrantedAt,
    string? RevokedBy,
    DateTimeOffset? RevokedAt);
