using LS.Application.Features.HR.Employees.Contracts.Dtos;
using LS.SharedKernel.Features.HR.Employees.Dtos;

namespace LS.Application.Features.HR.Employees.Contracts.Interfaces;

/// <summary>
/// HR-owned employee reads and writes that IAM needs when it creates or links a user account.
/// IAM never touches HR persistence directly.
/// </summary>
public interface IEmployeeAccountDirectory
{
    /// <summary>The identity details of an employee that is not deleted, or null.</summary>
    Task<EmployeeAccountProfile?> FindAsync(Guid employeeId, CancellationToken cancellationToken);

    /// <summary>
    /// Creates the employee record for an existing user. <paramref name="linkAccount"/> runs inside the HR
    /// transaction with the new employee id; an exception from it rolls the new employee back.
    /// </summary>
    Task<EmployeeResponse> CreateForExistingUserAsync(
        NewLinkedEmployee employee,
        Func<Guid, Task> linkAccount,
        CancellationToken cancellationToken);
}
