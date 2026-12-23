using System;

namespace LS.SharedKernel.Extensions;

public static class KenyaTimeExtensions
{
    /// <summary>
    /// The same moment on Kenya's clock, for display. ToLocalTime is not used: it follows the host's time zone,
    /// which in the containers is UTC, so anything after midnight in Kenya would show the day before.
    /// </summary>
    public static DateTimeOffset ToKenyaTime(this DateTimeOffset moment) => moment.ToOffset(TimeSpan.FromHours(3));
}
