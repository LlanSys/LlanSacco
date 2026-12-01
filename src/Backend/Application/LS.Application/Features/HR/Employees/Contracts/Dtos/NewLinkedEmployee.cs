using LS.SharedKernel.Features.HR.Employees.Dtos;

namespace LS.Application.Features.HR.Employees.Contracts.Dtos;

/// <summary>An employee record to create for a user who already has an account.</summary>
public sealed record NewLinkedEmployee(
    CreateEmployeeRequest Details,
    string NationalId,
    string FirstName,
    string LastName,
    string CreatedBy);
