using LS.SharedKernel.Dtos.Common;

namespace LS.UI.Blazor.Features.CheckOff;

internal static class CheckOffMessages
{
    /// <summary>What went wrong, naming the field when the request was not valid.</summary>
    public static string ReasonOf<T>(this AppResponse<T> response, string fallback) =>
        response.Error?.ValidationErrors?.Values.SelectMany(messages => messages).FirstOrDefault()
        ?? response.Error?.Message
        ?? fallback;
}
