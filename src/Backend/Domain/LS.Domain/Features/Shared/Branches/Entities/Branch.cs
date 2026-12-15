using LS.Domain.Shared.Entities;

namespace LS.Domain.Features.Shared.Branches.Entities;

/// <summary>
/// A place the SACCO serves members from. Each workspace has exactly one head office. A branch is retired by deactivation,
/// never deleted, because journal lines and staff assignments keep pointing to it.
/// </summary>
public sealed class Branch : BaseEntity
{
    public const int CodeMaxLength = 20;
    public const int NameMaxLength = 120;
    public const string HeadOfficeCode = "HQ";
    public const string HeadOfficeName = "Head Office";

    public string Code { get; private set; } = string.Empty;
    public string Name { get; private set; } = string.Empty;
    public bool IsHeadOffice { get; private set; }
    public bool IsActive { get; private set; } = true;

    private Branch()
    {
    }

    public static Branch Create(Guid tenantId, string code, string name, bool isHeadOffice, string createdBy)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(code);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentException.ThrowIfNullOrWhiteSpace(createdBy);

        return new Branch
        {
            Id = Guid.CreateVersion7(),
            TenantId = tenantId,
            Code = NormalizeCode(code),
            Name = name.Trim(),
            IsHeadOffice = isHeadOffice,
            CreatedBy = createdBy.Trim()
        };
    }

    public static string NormalizeCode(string code)
    {
        ArgumentNullException.ThrowIfNull(code);
        return code.Trim().ToUpperInvariant();
    }

    public void Rename(string code, string name, string updatedBy)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(code);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentException.ThrowIfNullOrWhiteSpace(updatedBy);

        Code = NormalizeCode(code);
        Name = name.Trim();
        SetUpdatedInfo(updatedBy);
    }

    public void Deactivate(string updatedBy)
    {
        if (IsHeadOffice)
        {
            throw new InvalidOperationException("The head office cannot be deactivated.");
        }

        IsActive = false;
        SetUpdatedInfo(updatedBy);
    }

    public void Reactivate(string updatedBy)
    {
        IsActive = true;
        SetUpdatedInfo(updatedBy);
    }

    public void MakeHeadOffice(string updatedBy)
    {
        if (!IsActive)
        {
            throw new InvalidOperationException("An inactive branch cannot be the head office.");
        }

        IsHeadOffice = true;
        SetUpdatedInfo(updatedBy);
    }

    public void StopBeingHeadOffice(string updatedBy)
    {
        IsHeadOffice = false;
        SetUpdatedInfo(updatedBy);
    }
}
