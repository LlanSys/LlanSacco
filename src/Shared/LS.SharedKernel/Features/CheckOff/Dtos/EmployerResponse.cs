namespace LS.SharedKernel.Features.CheckOff.Dtos;

/// <param name="Owed">What the employer still owes for posted deductions. Negative when it has paid more.</param>
public sealed record EmployerResponse(
    Guid Id,
    string Name,
    string ContactPerson,
    string Email,
    string PhoneNumber,
    bool IsActive,
    int Members,
    decimal Owed);
