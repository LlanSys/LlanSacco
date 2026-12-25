namespace LS.SharedKernel.Features.CheckOff.Dtos;

/// <summary>How a member's deduction is split when the file gives only a total. All zero removes the instruction.</summary>
public sealed record CheckoffInstructionRequest(decimal Savings, decimal Shares, decimal LoanAmount, string? LoanNumber);
