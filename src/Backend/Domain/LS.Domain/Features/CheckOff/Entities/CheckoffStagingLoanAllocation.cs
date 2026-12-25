using System;
using LS.Domain.Shared.Entities;

namespace LS.Domain.Features.CheckOff.Entities;

public class CheckoffStagingLoanAllocation : BaseEntity
{
    public Guid CheckoffStagingRowId { get; set; }

    /// <summary>The loan the number belongs to, once validation has found it.</summary>
    public Guid? LoanId { get; set; }

    /// <summary>The loan number as the file or the instruction gave it.</summary>
    public string? LoanNumber { get; set; }
    /// <summary>Zero when a later split of the line no longer pays a loan.</summary>
    public decimal Amount { get; set; }

    // Navigation
    public CheckoffStagingRow StagingRow { get; set; } = null!;

    public static CheckoffStagingLoanAllocation Create(
        Guid tenantId,
        Guid checkoffStagingRowId,
        Guid? loanId,
        decimal amount,
        string createdBy,
        string? loanNumber = null)
    {
        return new CheckoffStagingLoanAllocation
        {
            TenantId = tenantId,
            CheckoffStagingRowId = checkoffStagingRowId,
            LoanId = loanId,
            Amount = amount,
            LoanNumber = loanNumber,
            CreatedBy = createdBy
        };
    }
}
