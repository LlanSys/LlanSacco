using LS.Application.Contracts.Interfaces.Common;
using LS.SharedKernel.Features.Accounting.Dtos;
using LS.SharedKernel.Dtos.Common;
using MediatR;
using System;

namespace LS.Application.Features.Accounting.Queries;

/// <param name="StartDate">The first Kenya day to include; the start of this calendar year when omitted.</param>
/// <param name="EndDate">The last Kenya day to include; today when omitted.</param>
public record GetIncomeStatementQuery(DateOnly? StartDate, DateOnly? EndDate) : IRequest<AppResponse<IncomeStatementResponse>>, IUncachedQuery
{
    string IUncachedQuery.CacheBypassReason => "Financial statements reflect journals posted for the requested date range.";
}
