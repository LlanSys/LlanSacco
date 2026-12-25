namespace LS.SharedKernel.Features.CheckOff.Dtos;

public sealed record EmployerRequest(string Name, string ContactPerson, string Email, string PhoneNumber, bool IsActive = true);
