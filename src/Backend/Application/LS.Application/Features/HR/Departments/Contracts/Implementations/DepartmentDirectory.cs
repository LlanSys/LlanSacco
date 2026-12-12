using LS.Application.Features.HR.Departments.Contracts.Interfaces;
using LS.Domain.Features.HR.Contracts;

namespace LS.Application.Features.HR.Departments.Contracts.Implementations;

internal sealed class DepartmentDirectory(IHrUnitOfWork unitOfWork) : IDepartmentDirectory
{
    public async Task<IReadOnlyDictionary<Guid, string>> GetNamesAsync(
        IReadOnlyCollection<Guid> departmentIds, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(departmentIds);

        if (departmentIds.Count == 0)
        {
            return new Dictionary<Guid, string>();
        }

        var ids = departmentIds.Distinct().ToArray();
        var departments = await unitOfWork.DepartmentRepository
            .ListAsync(
                query => query
                    .Where(department => ids.Contains(department.Id))
                    .Select(department => new { department.Id, department.Name }),
                cancellationToken)
            .ConfigureAwait(false);

        return departments.ToDictionary(department => department.Id, department => department.Name);
    }
}
