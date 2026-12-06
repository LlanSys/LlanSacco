namespace LS.Application.Features.IAM.Users.Contracts.Interfaces;

/// <summary>Checks, without consuming it, whether a set-password or recovery link can still set an account's password.</summary>
public interface IPasswordResetLinkInspector
{
    Task<bool> IsUsableAsync(string email, string token, CancellationToken cancellationToken);

    /// <summary>True when the link is a usable account activation (set-password) link rather than a recovery link.</summary>
    Task<bool> IsActivationAsync(string email, string token, CancellationToken cancellationToken);
}
