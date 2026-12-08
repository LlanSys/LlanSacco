using LS.Application.Contracts.Interfaces.Common;
using LS.Application.Features.Accounting.Contracts.Interfaces;
using LS.Application.Features.Accounting.Services;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.Accounting.Dtos;
using MediatR;

namespace LS.Application.Features.Accounting.Queries;

/// <summary>Lists what Finance can choose ledger accounts for.</summary>
public sealed record GetLedgerSubjectsQuery : IRequest<AppResponse<IReadOnlyList<LedgerSubjectResponse>>>, IUncachedQuery
{
    string IUncachedQuery.CacheBypassReason => "A product added a moment ago must be available to map.";
}

internal sealed class GetLedgerSubjectsQueryHandler(LedgerSubjectCatalog catalog, IEnumerable<ILedgerSubjectItems> sources)
    : IRequestHandler<GetLedgerSubjectsQuery, AppResponse<IReadOnlyList<LedgerSubjectResponse>>>
{
    public async Task<AppResponse<IReadOnlyList<LedgerSubjectResponse>>> Handle(GetLedgerSubjectsQuery request, CancellationToken cancellationToken)
    {
        var found = new List<LedgerSubjectItem>();

        foreach (var source in sources)
        {
            found.AddRange(await source.ListAsync(cancellationToken).ConfigureAwait(false));
        }

        var items = found.ToLookup(item => item.Subject);

        return AppResponses.Success<IReadOnlyList<LedgerSubjectResponse>>(
        [
            .. catalog.All.Select(subject => new LedgerSubjectResponse(
                subject.Code,
                subject.Name,
                subject.AppliesTo,
                subject.ControlType.ToString(),
                subject.InterestType?.ToString(),
                [.. items[subject.Code].OrderBy(item => item.Name).Select(item => new LedgerSubjectItemResponse(item.Id, item.Name))]))
        ]);
    }
}
