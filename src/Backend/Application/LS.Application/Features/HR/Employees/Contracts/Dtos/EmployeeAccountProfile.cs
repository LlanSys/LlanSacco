namespace LS.Application.Features.HR.Employees.Contracts.Dtos;

/// <summary>The employee details IAM copies onto a user account.</summary>
public sealed record EmployeeAccountProfile(
    Guid Id,
    string FirstName,
    string LastName,
    string Email,
    string PhoneNumber,
    string IdNumber);
