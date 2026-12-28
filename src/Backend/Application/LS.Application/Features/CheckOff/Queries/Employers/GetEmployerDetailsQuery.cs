using LS.Application.Contracts.Interfaces.Common;
using LS.Application.Features.Membership.Contracts.Interfaces;
using LS.Domain.Features.CheckOff.Contracts;
using LS.Domain.Features.CheckOff.Enums;
using LS.Domain.Shared.Contracts.Common;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.CheckOff.Dtos;
using MediatR;

namespace LS.Application.Features.CheckOff.Queries.Employers;

/// <summary>An employer with its current members, and the latest entries of what it owes and has paid.</summary>
public sealed record GetEmployerDetailsQuery(Guid EmployerId) : IRequest<AppResponse<EmployerDetailsResponse>>, IUncachedQuery
{
    string IUncachedQuery.CacheBypassReason => "What an employer owes changes with every batch and payment.";
}

internal sealed class GetEmployerDetailsQueryHandler(
    ICheckOffUnitOfWork unitOfWork,
    IMemberDirectory members,
    ICurrentTenantProvider tenantProvider) : IRequestHandler<GetEmployerDetailsQuery, AppResponse<EmployerDetailsResponse>>
{
    private const int StatementLength = 100;

    public async Task<AppResponse<EmployerDetailsResponse>> Handle(GetEmployerDetailsQuery query, CancellationToken cancellationToken)
    {
        var tenantId = tenantProvider.TenantId;
        var employerId = query.EmployerId;
        var employers = await EmployerMapping.ReadAsync(unitOfWork, tenantId, employerId, cancellationToken).ConfigureAwait(false);

        return employers is not [var employer]
            ? AppResponses.NotFound<EmployerDetailsResponse>("Employer not found.")
            : AppResponses.Success(new EmployerDetailsResponse(
                employer,
                await GetMembersAsync(tenantId, employerId, cancellationToken).ConfigureAwait(false),
                await GetStatementAsync(tenantId, employerId, cancellationToken).ConfigureAwait(false)));
    }

    private async Task<List<EmployedMemberResponse>> GetMembersAsync(Guid tenantId, Guid employerId, CancellationToken cancellationToken)
    {
        var employments = await unitOfWork.MemberEmploymentRepository.ListAsync(
            q => q.Where(e => e.TenantId == tenantId && e.EmployerId == employerId && e.IsActive).OrderBy(e => e.EmployeePayrollNumber),
            cancellationToken)
            .ConfigureAwait(false);

        var instructions = (await unitOfWork.CheckoffInstructionRepository.ListAsync(
            q => q.Where(i => i.TenantId == tenantId && i.IsActive && i.MemberEmployment.EmployerId == employerId), cancellationToken)
            .ConfigureAwait(false))
            .ToDictionary(
                i => i.MemberEmploymentId,
                i => new CheckoffInstructionRequest(i.ExpectedSavingsAmount, i.ExpectedSharesAmount, i.ExpectedLoanAmount, i.LoanNumber));

        var names = await members.GetDisplayNamesAsync([.. employments.Select(e => e.MemberId).Distinct()], cancellationToken).ConfigureAwait(false);

        return employments.ConvertAll(e => new EmployedMemberResponse(
            e.Id,
            e.MemberId,
            names.GetValueOrDefault(e.MemberId, "Unknown member"),
            e.EmployeePayrollNumber,
            instructions.GetValueOrDefault(e.Id)));
    }

    private async Task<List<EmployerStatementLine>> GetStatementAsync(Guid tenantId, Guid employerId, CancellationToken cancellationToken)
    {
        var batches = await unitOfWork.CheckoffBatchRepository.ListAsync(
            q => q.Where(b => b.TenantId == tenantId && b.EmployerId == employerId && b.StagingRows.Any(r => r.PostedAmount != 0))
                .OrderByDescending(b => b.PostingStartedAt)
                .Take(StatementLength)
                .Select(b => new
                {
                    b.BatchReference,
                    Date = b.PostedAt ?? b.PostingStartedAt ?? b.ReceivedDate,
                    Total = b.StagingRows.Sum(r => r.PostedAmount)
                }),
            cancellationToken)
            .ConfigureAwait(false);

        var payments = await unitOfWork.EmployerPaymentRepository.ListAsync(
            q => q.Where(p => p.TenantId == tenantId && p.EmployerId == employerId).OrderByDescending(p => p.PaidOn).Take(StatementLength),
            cancellationToken)
            .ConfigureAwait(false);

        var paymentIds = payments.ConvertAll(p => p.Id);
        var requested = (await unitOfWork.CheckoffReversalRepository.ListAsync(
            q => q.Where(r => r.TenantId == tenantId && r.Status == CheckoffReversalStatus.Pending
                && r.EmployerPaymentId != null && paymentIds.Contains(r.EmployerPaymentId.Value))
                .Select(r => r.EmployerPaymentId!.Value),
            cancellationToken)
            .ConfigureAwait(false))
            .ToHashSet();

        var reversals = await unitOfWork.CheckoffReversalRepository.ListAsync(
            q => q.Where(r => r.TenantId == tenantId && r.EmployerId == employerId && r.Lines.Any(l => l.ReversedAmount != 0))
                .OrderByDescending(r => r.DecidedAt)
                .Take(StatementLength)
                .Join(
                    unitOfWork.CheckoffBatchRepository.FindAll(),
                    r => r.CheckoffBatchId,
                    b => b.Id,
                    (r, b) => new { b.BatchReference, Date = r.DecidedAt!.Value, Total = r.Lines.Sum(l => l.ReversedAmount) }),
            cancellationToken)
            .ConfigureAwait(false);

        return
        [
            .. batches.Select(b => new EmployerStatementLine(b.Date, "Deductions posted", b.BatchReference, b.Total, 0))
                .Concat(reversals.Select(r => new EmployerStatementLine(r.Date, "Deductions reversed", r.BatchReference, -r.Total, 0)))
                .Concat(payments.Select(p => new EmployerStatementLine(
                    new DateTimeOffset(p.PaidOn.ToDateTime(new TimeOnly(12, 0)), TimeSpan.FromHours(3)),
                    requested.Contains(p.Id) ? "Payment received (reversal requested)" : "Payment received",
                    p.Reference,
                    0,
                    p.Amount,
                    p.ReversedAt is null && !requested.Contains(p.Id) ? p.Id : null)))
                .Concat(payments.Where(p => p.ReversedAt is not null).Select(p => new EmployerStatementLine(
                    p.ReversedAt!.Value, "Payment reversed", p.Reference, 0, -p.Amount)))
                .OrderByDescending(line => line.Date)
                .Take(StatementLength)
        ];
    }
}
