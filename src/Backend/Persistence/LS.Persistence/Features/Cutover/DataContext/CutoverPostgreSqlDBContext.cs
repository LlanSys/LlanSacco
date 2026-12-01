using LS.Domain.Shared.Contracts.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace LS.Persistence.Features.Cutover.DataContext;

public class CutoverPostgreSqlDBContext(
    DbContextOptions<CutoverPostgreSqlDBContext> options,
    ICurrentTenantProvider? tenantProvider = null,
    ICurrentActorProvider? actorProvider = null,
    ILogger<CutoverDBContext>? logger = null)
    : CutoverDBContext(options, tenantProvider, actorProvider, logger);
