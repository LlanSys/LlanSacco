using LS.Application.Features.HR.Employees.Contracts.Dtos;
using LS.Application.Features.HR.Employees.Contracts.Interfaces;
using LS.Application.Features.HR.Employees.Mappings;
using LS.Domain.Features.HR.Contracts;
using LS.Domain.Features.HR.Employees.Entities;
using LS.SharedKernel.Features.HR.Employees.Dtos;
using LS.SharedKernel.Features.Shared.Phone;
using Microsoft.EntityFrameworkCore;

namespace LS.Infrastructure.Features.HR.Employees.Contracts.Implementations;

internal sealed class EmployeeAccountDirectory(
    IHrUnitOfWork hrUnitOfWork,
    IEmployeeNumberGenerator employeeNumberGenerator) : IEmployeeAccountDirectory
{
    public async Task<EmployeeAccountProfile?> FindAsync(Guid employeeId, CancellationToken cancellationToken)
    {
        var employee = await hrUnitOfWork.EmployeeRepository
            .FindByCondition(e => e.Id == employeeId)
            .AsNoTracking()
            .SingleOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

        return employee is null
            ? null
            : new EmployeeAccountProfile(
                employee.Id,
                employee.FirstName,
                employee.LastName,
                employee.Email,
                employee.PhoneNumber,
                employee.IdNumber);
    }

    public async Task<EmployeeResponse> CreateForExistingUserAsync(
        NewLinkedEmployee employee,
        Func<Guid, Task> linkAccount,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(employee);
        ArgumentNullException.ThrowIfNull(linkAccount);

        var details = employee.Details;
        var employeeNumber = await employeeNumberGenerator.GenerateAsync(details.DepartmentId, cancellationToken).ConfigureAwait(false);
        var phone = PhoneNumberFormatter.Normalize(
            details.CountryCode,
            details.PhoneNationalNumber,
            details.PhoneNumber);

        var created = Employee.Create(
            employeeNumber,
            details.Email,
            employee.FirstName,
            employee.LastName,
            employee.NationalId,
            phone.CountryCode,
            phone.NationalNumber,
            phone.E164,
            details.DepartmentId,
            details.ManagerId,
            employee.CreatedBy);

        await hrUnitOfWork.ExecuteInTransactionAsync(async () =>
        {
            await hrUnitOfWork.EmployeeRepository.CreateAsync(created, cancellationToken).ConfigureAwait(false);

            await linkAccount(created.Id).ConfigureAwait(false);

            await hrUnitOfWork.CompleteAsync(cancellationToken).ConfigureAwait(false);
            return true;

        }, cancellationToken).ConfigureAwait(false);

        return created.ToEmployeeResponse();
    }
}
