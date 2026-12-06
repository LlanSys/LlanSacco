using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.WebUtilities;

namespace LS.Infrastructure.Features.IAM.Users.Security;

/// <summary>
/// A random 256-bit credential (43 URL-safe characters) shown once; only its SHA-256 hash is stored. Ported from
/// StarterTemplate.
/// </summary>
internal static class SingleUseCredential
{
    public const int Length = 43;

    public static string Create() => WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(32));

    public static string Hash(string credential) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(credential)));
}
