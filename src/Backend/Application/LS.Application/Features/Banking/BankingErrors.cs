using LS.SharedKernel.Dtos.Common;

namespace LS.Application.Features.Banking;

internal static class BankingErrors
{
    public static AppError MemberCannotPayIn { get; } =
        AppError.BusinessRule("This member has not been approved, or is no longer a member.");
}
