namespace LS.Infrastructure.Features.IAM.AspNetCoreIdentity.CommandHandlers;

internal static class PasskeyChallengeKeys
{
    internal static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(5);

    internal static string Registration(string userId) => $"PasskeyRegistration:{userId}";

    internal static string Assertion(Guid correlationId) => $"PasskeyAssertion:{correlationId:D}";
}
