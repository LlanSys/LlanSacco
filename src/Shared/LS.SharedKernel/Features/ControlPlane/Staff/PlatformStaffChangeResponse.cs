namespace LS.SharedKernel.Features.ControlPlane.Staff;

public sealed record PlatformStaffChangeResponse(
    Guid Id, string ActorId, string Action, string Reason, IReadOnlyList<string> PreviousPermissions,
    IReadOnlyList<string> CurrentPermissions, DateTimeOffset OccurredAt);
