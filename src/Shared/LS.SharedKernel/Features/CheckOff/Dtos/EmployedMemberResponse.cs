namespace LS.SharedKernel.Features.CheckOff.Dtos;

public sealed record EmployedMemberResponse(
    Guid EmploymentId,
    Guid MemberId,
    string MemberName,
    string PayrollNumber,
    CheckoffInstructionRequest? Instruction);
