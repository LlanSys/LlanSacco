using LS.Application.Features.Banking.Contracts;
using LS.Application.Features.Banking.Contracts.Interfaces;
using LS.Application.Features.Loans.Contracts;
using LS.Application.Features.Loans.Contracts.Interfaces;
using LS.Domain.Features.CheckOff.Contracts;
using LS.Domain.Features.CheckOff.Entities;
using LS.Domain.Shared.Contracts.Common;
using LS.SharedKernel.Extensions;

namespace LS.Application.Features.CheckOff.Services;

/// <summary>Works out where each deduction goes, and finds what Banking and Loans would refuse before anything is posted.</summary>
internal sealed class CheckoffLineChecks(
    ICheckOffUnitOfWork unitOfWork,
    ICheckoffDepositTargets depositTargets,
    ILoanOwnershipQueries loans,
    ICurrentActorProvider actorProvider)
{
    /// <summary>Splits the lines that gave only a total, then looks up everything the checks need.</summary>
    /// <param name="employments">Those a payroll number of the batch matches without doubt.</param>
    public async Task<PreparedLines> PrepareAsync(
        Guid tenantId, IReadOnlyList<CheckoffStagingRow> rows, IReadOnlyList<MemberEmployment> employments, CancellationToken cancellationToken)
    {
        var splitProblems = new Dictionary<Guid, string>();
        var allocations = new List<CheckoffStagingLoanAllocation>();

        foreach (var ids in rows.Where(row => row.IsTotalOnly || row.AmountForLoans > 0).Select(row => row.Id).Chunk(500))
        {
            allocations.AddRange(await unitOfWork.CheckoffStagingLoanAllocationRepository
                .ListAsync(q => q.Where(a => a.TenantId == tenantId && ids.Contains(a.CheckoffStagingRowId)), cancellationToken)
                .ConfigureAwait(false));
        }

        if (rows.Any(row => row.IsTotalOnly))
        {
            await SplitAsync(tenantId, rows, employments, allocations, splitProblems, cancellationToken).ConfigureAwait(false);
        }

        var deposits = rows.Any(row => row.AmountForSavings > 0 || row.AmountForShares > 0)
            ? await depositTargets.CheckAsync(tenantId, cancellationToken).ConfigureAwait(false)
            : new CheckoffDepositCheck(null, null, 0);

        var numbers = allocations.Select(a => a.LoanNumber).OfType<string>().ToArray();
        var found = numbers.Length == 0
            ? new Dictionary<string, RepayableLoan>(StringComparer.Ordinal)
            : await loans.FindByNumbersAsync(tenantId, numbers, cancellationToken).ConfigureAwait(false);

        foreach (var allocation in allocations)
        {
            if (allocation.LoanNumber is { } number && allocation.LoanId != found.GetValueOrDefault(number)?.Id)
            {
                allocation.LoanId = found.GetValueOrDefault(number)?.Id;
                await unitOfWork.CheckoffStagingLoanAllocationRepository.UpdateAsync(allocation, cancellationToken).ConfigureAwait(false);
            }
        }

        return new PreparedLines(splitProblems, deposits, allocations.Where(a => a.Amount != 0).ToLookup(a => a.CheckoffStagingRowId), found);
    }

    private async Task SplitAsync(
        Guid tenantId,
        IReadOnlyList<CheckoffStagingRow> rows,
        IReadOnlyList<MemberEmployment> employments,
        List<CheckoffStagingLoanAllocation> allocations,
        Dictionary<Guid, string> problems,
        CancellationToken cancellationToken)
    {
        var instructions = new Dictionary<Guid, CheckoffInstruction>();

        foreach (var ids in employments.Select(employment => employment.Id).Chunk(500))
        {
            foreach (var instruction in await unitOfWork.CheckoffInstructionRepository
                .ListAsync(q => q.Where(i => i.TenantId == tenantId && i.IsActive && ids.Contains(i.MemberEmploymentId)), cancellationToken)
                .ConfigureAwait(false))
            {
                instructions[instruction.MemberEmploymentId] = instruction;
            }
        }

        var byPayrollNumber = employments.ToDictionary(e => e.EmployeePayrollNumber, e => instructions.GetValueOrDefault(e.Id), StringComparer.Ordinal);

        foreach (var row in rows.Where(row => row.IsTotalOnly))
        {
            // The instruction may have changed since this batch was last validated, so an earlier split is cleared.
            var allocation = allocations.Find(a => a.CheckoffStagingRowId == row.Id);

            if (allocation is not null)
            {
                (allocation.LoanId, allocation.LoanNumber, allocation.Amount) = (null, null, 0);
                await unitOfWork.CheckoffStagingLoanAllocationRepository.UpdateAsync(allocation, cancellationToken).ConfigureAwait(false);
            }

            (row.AmountForSavings, row.AmountForShares, row.AmountForLoans) = (0, 0, 0);
            var instruction = byPayrollNumber.GetValueOrDefault(row.RawPayrollNumber);

            if (instruction is null)
            {
                problems[row.Id] = "The file gives only a total, and this member has no saved instruction to split it.";
                continue;
            }

            var expected = instruction.ExpectedSavingsAmount + instruction.ExpectedSharesAmount + instruction.ExpectedLoanAmount;

            if (expected != row.TotalDeducted)
            {
                problems[row.Id] = $"The total is {row.TotalDeducted.ToKes()}, but the member's instruction adds up to {expected.ToKes()}.";
                continue;
            }

            (row.AmountForSavings, row.AmountForShares, row.AmountForLoans) =
                (instruction.ExpectedSavingsAmount, instruction.ExpectedSharesAmount, instruction.ExpectedLoanAmount);

            if (instruction.ExpectedLoanAmount == 0)
            {
                continue;
            }

            if (allocation is not null)
            {
                (allocation.LoanNumber, allocation.Amount) = (instruction.LoanNumber, instruction.ExpectedLoanAmount);
                await unitOfWork.CheckoffStagingLoanAllocationRepository.UpdateAsync(allocation, cancellationToken).ConfigureAwait(false);
                continue;
            }

            allocation = CheckoffStagingLoanAllocation.Create(
                tenantId, row.Id, null, instruction.ExpectedLoanAmount, actorProvider.ActorId, instruction.LoanNumber);

            await unitOfWork.CheckoffStagingLoanAllocationRepository.CreateAsync(allocation, cancellationToken).ConfigureAwait(false);
            allocations.Add(allocation);
        }
    }
}
