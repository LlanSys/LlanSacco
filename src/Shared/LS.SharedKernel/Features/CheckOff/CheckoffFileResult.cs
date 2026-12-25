using LS.SharedKernel.Features.CheckOff.Dtos;

namespace LS.SharedKernel.Features.CheckOff;

/// <summary>The deductions in a file, or why it cannot be used. There are never rows and errors together.</summary>
public sealed record CheckoffFileResult(IReadOnlyList<CheckoffRowRequest> Rows, IReadOnlyList<string> Errors);
