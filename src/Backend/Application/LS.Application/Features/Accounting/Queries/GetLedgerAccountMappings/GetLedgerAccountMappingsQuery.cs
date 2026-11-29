using LS.Application.Contracts.Interfaces.Common;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.Accounting.Dtos;
using MediatR;

namespace LS.Application.Features.Accounting.Queries.GetLedgerAccountMappings;

public record GetLedgerAccountMappingsQuery : IRequest<AppResponse<IReadOnlyList<LedgerAccountMappingResponse>>>, IUncachedQuery
{
    string IUncachedQuery.CacheBypassReason => "Ledger account mapping administration must show the posting configuration currently in force.";
}
