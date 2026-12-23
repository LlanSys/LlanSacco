using LS.SharedKernel.Dtos.Common;

namespace LS.Application.Features.Accounting.Services;

/// <param name="Refusal">Why the approval is refused, or null when it is accepted.</param>
/// <param name="CompletesJournal">Whether the journal has every approval it needs once this one is recorded.</param>
internal sealed record ApprovalDecision(AppError? Refusal, bool CountsAsSenior, bool CompletesJournal);
