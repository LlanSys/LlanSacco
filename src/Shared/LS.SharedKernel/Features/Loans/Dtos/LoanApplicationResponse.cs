using System;
using System.Collections.Generic;

namespace LS.SharedKernel.Features.Loans.Dtos;

public record LoanApplicationResponse
{
    public Guid Id { get; init; }
    public string ApplicationNumber { get; init; } = string.Empty;
    public Guid MemberId { get; init; }
    public string MemberName { get; init; } = string.Empty;
    public Guid LoanProductId { get; init; }
    public string ProductName { get; init; } = string.Empty;
    public decimal PrincipalAmount { get; init; }
    public int TermInMonths { get; init; }
    public decimal InterestRate { get; init; }
    public string Status { get; init; } = string.Empty;
    public DateTimeOffset ApplicationDate { get; init; }
    public decimal OutstandingPrincipal { get; init; }
    public decimal OutstandingInterest { get; init; }
    public decimal PendingRecoveryPrincipal { get; init; }
    public string? SecurityFailure { get; init; }
    public List<LoanGuarantorResponse> Guarantors { get; init; } = new();
}


