using LS.Domain.Shared;
using LS.Domain.Shared.Contracts.Common;

namespace LS.Domain.Features.ControlPlane.Modules.Entities;

/// <summary>A product module an operator can assign to workspaces, and the modules it needs to work.</summary>
public sealed class ModuleDefinition : IAuditable
{
    /// <summary>The modules every workspace has from the start and cannot lose.</summary>
    public static IReadOnlyList<string> EssentialKeys { get; } = Array.AsReadOnly(["core", "iam"]);

    private string _key = string.Empty;
    private string[] _dependencyKeys = [];

    public Guid Id { get; set; } = Guid.CreateVersion7();
    public required string Key { get => _key; set => _key = ModuleKeys.Normalize(value); }
    public required string Name { get; set; }
    public string Description { get; set; } = string.Empty;
    public string[] DependencyKeys { get => _dependencyKeys; set => _dependencyKeys = [.. value.Select(ModuleKeys.Normalize)]; }
    public bool IsActive { get; set; } = true;
    public bool IsRetired { get; private set; }

    /// <summary>Every workspace has the essential modules; they cannot be disabled or retired.</summary>
    public bool IsEssential => EssentialKeys.Contains(Key, StringComparer.Ordinal);

    public DateTimeOffset CreatedAt { get; set; }
    public required string CreatedBy { get; set; }
    public DateTimeOffset? UpdatedAt { get; set; }
    public string? UpdatedBy { get; set; }
    public byte[] RowVersion { get; set; } = [];

    /// <summary>
    /// Enables, disables or retires the module. Retirement is final. Returns <see langword="false"/> and changes nothing
    /// when the module is already retired, or is essential and would stop being available.
    /// </summary>
    public bool ChangeAvailability(DateTimeOffset now, bool active, bool retire, string actor)
    {
        if (IsRetired || (IsEssential && (!active || retire)))
        {
            return false;
        }

        IsActive = active && !retire;
        IsRetired = retire;
        UpdatedBy = actor;
        UpdatedAt = now;
        return true;
    }
}
