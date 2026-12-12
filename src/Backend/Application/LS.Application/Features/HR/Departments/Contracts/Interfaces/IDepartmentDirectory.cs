namespace LS.Application.Features.HR.Departments.Contracts.Interfaces;

/// <summary>HR-owned department reads for other contexts. IAM never touches HR persistence directly.</summary>
public interface IDepartmentDirectory
{
    /// <summary>The names of the given departments, keyed by id, including inactive ones. Unknown ids are left out.</summary>
    Task<IReadOnlyDictionary<Guid, string>> GetNamesAsync(IReadOnlyCollection<Guid> departmentIds, CancellationToken cancellationToken);
}
