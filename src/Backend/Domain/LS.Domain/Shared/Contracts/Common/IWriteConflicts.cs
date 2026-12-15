namespace LS.Domain.Shared.Contracts.Common;

/// <summary>
/// Recognises a save that lost a race to a concurrent writer: refused by a unique index or by a row-version check. A
/// handler can then answer Conflict instead of failing.
/// </summary>
public interface IWriteConflicts
{
    bool IsConflict(Exception exception);
}
