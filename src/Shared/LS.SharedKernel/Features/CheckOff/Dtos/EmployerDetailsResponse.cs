namespace LS.SharedKernel.Features.CheckOff.Dtos;

public sealed record EmployerDetailsResponse(
    EmployerResponse Employer,
    List<EmployedMemberResponse> Members,
    List<EmployerStatementLine> Statement);
