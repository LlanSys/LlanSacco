using LS.Application.Contracts.Interfaces.Common;
using LS.SharedKernel.Features.Accounting.Dtos;
using LS.SharedKernel.Dtos.Common;
using MediatR;
using System;

namespace LS.Application.Features.Accounting.Queries;

/// <param name="AsOfDate">The last Kenya day to include; today when omitted.</param>
public record GetBalanceSheetQuery(DateOnly? AsOfDate) : IRequest<AppResponse<BalanceSheetResponse>>, IUncachedQuery
{
    string IUncachedQuery.CacheBypassReason => "The as-of balance sheet must include corrections posted since the last read.";
}
