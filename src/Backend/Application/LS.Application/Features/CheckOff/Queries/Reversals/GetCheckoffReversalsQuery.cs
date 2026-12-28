using LS.Application.Contracts.Interfaces.Common;
using LS.Application.Features.Shared.Actors.Contracts.Interfaces;
using LS.Domain.Features.CheckOff.Contracts;
using LS.Domain.Features.CheckOff.Entities;
using LS.Domain.Features.CheckOff.Enums;
using LS.Domain.Shared.Contracts.Common;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.CheckOff.Dtos;
using MediatR;

namespace LS.Application.Features.CheckOff.Queries.Reversals;

/// <summary>Reversal requests, newest first. An approver sees everyone's; anyone else sees their own.</summary>
public sealed record GetCheckoffReversalsQuery(CheckoffReversalsRequest Request)
    : IRequest<AppResponse<PagedResponse<CheckoffReversalResponse, Guid>>>, IUncachedQuery
{
    string IUncachedQuery.CacheBypassReason => "A decision and its progress must show at once.";
}

internal sealed class GetCheckoffReversalsQueryHandler(
    ICheckOffUnitOfWork unitOfWork,
    ICurrentTenantProvider tenantProvider,
    ICurrentActorProvider actorProvider,
    IActorPermissions permissions,
    IActorNames actors,
    TimeProvider clock)
    : IRequestHandler<GetCheckoffReversalsQuery, AppResponse<PagedResponse<CheckoffReversalResponse, Guid>>>
{
    public async Task<AppResponse<PagedResponse<CheckoffReversalResponse, Guid>>> Handle(
        GetCheckoffReversalsQuery query, CancellationToken cancellationToken)
    {
        var request = query.Request;
        var tenantId = tenantProvider.TenantId;
        var actor = actorProvider.ActorId;
        var canDecide = await permissions
            .HasPermissionAsync(actor, CheckoffReversalRules.ApprovePermission, cancellationToken)
            .ConfigureAwait(false);

        IQueryable<CheckoffReversal> Matching(IQueryable<CheckoffReversal> reversals) => reversals.Where(r =>
            r.TenantId == tenantId
            && (canDecide || r.CreatedBy == actor)
            && (!request.OpenOnly || r.Status == CheckoffReversalStatus.Pending || r.Status == CheckoffReversalStatus.Reversing
                || r.Lines.Any(l => l.Status == CheckoffReversalLineStatus.PartlyReversed)));

        var total = await unitOfWork.CheckoffReversalRepository.CountAsync(Matching, cancellationToken).ConfigureAwait(false);
        var reversals = await unitOfWork.CheckoffReversalRepository
            .ListAsync(
                q => Matching(q)
                    .OrderByDescending(r => r.CreatedAt)
                    .ThenByDescending(r => r.Id)
                    .Skip((request.Page - 1) * request.PageSize)
                    .Take(request.PageSize)
                    .Select(r => new
                    {
                        Reversal = r,
                        Lines = r.Lines.Count,
                        Reversed = r.Lines.Sum(l => l.ReversedAmount),
                        HasPartlyReversed = r.Lines.Any(l => l.Status == CheckoffReversalLineStatus.PartlyReversed)
                    }),
                cancellationToken)
            .ConfigureAwait(false);

        var employerIds = reversals.Select(r => r.Reversal.EmployerId).Distinct().ToArray();
        var batchIds = reversals.Select(r => r.Reversal.CheckoffBatchId).OfType<Guid>().Distinct().ToArray();
        var paymentIds = reversals.Select(r => r.Reversal.EmployerPaymentId).OfType<Guid>().ToArray();

        var employers = (await unitOfWork.EmployerRepository
            .ListAsync(q => q.Where(e => employerIds.Contains(e.Id)).Select(e => new { e.Id, e.Name }), cancellationToken)
            .ConfigureAwait(false))
            .ToDictionary(employer => employer.Id, employer => employer.Name);

        var batches = (await unitOfWork.CheckoffBatchRepository
            .ListAsync(q => q.Where(b => batchIds.Contains(b.Id)), cancellationToken)
            .ConfigureAwait(false))
            .ToDictionary(batch => batch.Id);

        var payments = (await unitOfWork.EmployerPaymentRepository
            .ListAsync(q => q.Where(p => paymentIds.Contains(p.Id)), cancellationToken)
            .ConfigureAwait(false))
            .ToDictionary(payment => payment.Id);

        var names = await actors
            .GetAsync(reversals.SelectMany(r => new[] { r.Reversal.CreatedBy, r.Reversal.DecidedBy }).OfType<string>(), cancellationToken)
            .ConfigureAwait(false);

        var now = clock.GetUtcNow();
        var pages = (total + request.PageSize - 1) / request.PageSize;
        return AppResponses.Success(new PagedResponse<CheckoffReversalResponse, Guid>
        {
            Items =
            [
                .. reversals.Select(row =>
                {
                    var reversal = row.Reversal;
                    var batch = reversal.CheckoffBatchId is { } batchId ? batches[batchId] : null;
                    var payment = reversal.EmployerPaymentId is { } paymentId ? payments[paymentId] : null;
                    var reversed = payment?.ReversedAt is not null && reversal.Status == CheckoffReversalStatus.Completed ? reversal.Amount : row.Reversed;
                    return new CheckoffReversalResponse(
                        reversal.Id,
                        reversal.CheckoffBatchId,
                        reversal.EmployerId,
                        employers[reversal.EmployerId],
                        batch?.BatchReference ?? payment!.Reference,
                        row.Lines,
                        reversal.Amount,
                        reversed,
                        reversal.Reason,
                        names[reversal.CreatedBy],
                        reversal.CreatedAt,
                        StatusOf(reversal, reversed),
                        reversal.DecidedBy is { } decider ? names[decider] : null,
                        reversal.DecidedAt,
                        reversal.DecisionReason,
                        canDecide
                            ? CheckoffReversalRules.WhyCannotDecide(reversal, batch, payment, actor)?.Message
                            : "You do not have permission to decide reversals.",
                        reversal.Status == CheckoffReversalStatus.Pending && reversal.IsRequestedBy(actor),
                        canDecide
                            && CheckoffReversalRules.CanRetry(reversal, row.HasPartlyReversed, now)
                            && CheckoffReversalRules.WhyNotIndependent(reversal, batch, payment, actor) is null);
                })
            ],
            TotalRecords = total,
            TotalPages = pages,
            CurrentPage = request.Page,
            PageSize = request.PageSize,
            HasNextPage = request.Page < pages,
            IsFirstPage = request.Page == 1
        });
    }

    /// <summary>Once carried out, what became of the money.</summary>
    private static string StatusOf(CheckoffReversal reversal, decimal reversed) =>
        reversal.Status != CheckoffReversalStatus.Completed ? reversal.Status.ToString()
        : reversed <= 0 ? nameof(CheckoffReversalLineStatus.Refused)
        : reversed < reversal.Amount ? nameof(CheckoffReversalLineStatus.PartlyReversed)
        : nameof(CheckoffReversalLineStatus.Reversed);
}
