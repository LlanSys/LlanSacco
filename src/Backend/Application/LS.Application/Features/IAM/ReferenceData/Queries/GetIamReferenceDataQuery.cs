using LS.Application.Contracts.Interfaces.Common;
using LS.Application.Utilities;
using LS.Domain.Features.IAM.Contracts;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.IAM.ReferenceData.Dtos;
using MediatR;
using Microsoft.Extensions.Logging;

namespace LS.Application.Features.IAM.ReferenceData.Queries;


public sealed record GetIamReferenceDataQuery : IRequest<AppResponse<IamReferenceDataResponse>>, IUncachedQuery
{
    string IUncachedQuery.CacheBypassReason => "The choices depend on the modules the workspace has now.";
}
