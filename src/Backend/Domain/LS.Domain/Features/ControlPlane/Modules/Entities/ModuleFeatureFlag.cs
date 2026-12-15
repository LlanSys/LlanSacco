using LS.Domain.Shared;
using LS.Domain.Shared.Contracts.Common;

namespace LS.Domain.Features.ControlPlane.Modules.Entities;

/// <summary>Switches one feature of a module on or off, for the whole platform or for a single workspace.</summary>
public sealed class ModuleFeatureFlag : IAuditable
{
    private string _moduleKey = string.Empty;
    private string _key = string.Empty;

    public Guid Id { get; set; } = Guid.CreateVersion7();

    /// <summary>The workspace this row overrides, or <see cref="Guid.Empty"/> for the platform default.</summary>
    public Guid ScopeTenantId { get; set; }

    public required string ModuleKey { get => _moduleKey; set => _moduleKey = ModuleKeys.Normalize(value); }
    public required string Key { get => _key; set => _key = ModuleKeys.Normalize(value); }
    public required string Name { get; set; }
    public bool IsEnabled { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public required string CreatedBy { get; set; }
    public DateTimeOffset? UpdatedAt { get; set; }
    public string? UpdatedBy { get; set; }
    public byte[] RowVersion { get; set; } = [];
}
