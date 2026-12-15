using LS.Domain.Shared.Contracts.Common;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace LS.Persistence.Common;

public sealed class PostgresWriteConflicts : IWriteConflicts
{
    public bool IsConflict(Exception exception) =>
        exception is DbUpdateConcurrencyException
            or DbUpdateException { InnerException: PostgresException { SqlState: PostgresErrorCodes.UniqueViolation } };
}
