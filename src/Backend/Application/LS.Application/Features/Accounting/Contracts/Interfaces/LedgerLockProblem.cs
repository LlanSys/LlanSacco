namespace LS.Application.Features.Accounting.Contracts.Interfaces;

/// <param name="Blocks">Whether the year cannot be locked until this is resolved; otherwise it is only a warning.</param>
public sealed record LedgerLockProblem(string Message, bool Blocks);
