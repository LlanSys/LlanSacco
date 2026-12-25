namespace LS.SharedKernel.Features.CheckOff.Dtos;

/// <summary>A posted batch raises what the employer owes, and a payment lowers it.</summary>
public sealed record EmployerStatementLine(DateTimeOffset Date, string Description, string Reference, decimal Deducted, decimal Paid);
