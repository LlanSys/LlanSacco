namespace LS.SharedKernel.Dtos.Common;

/// <summary>One bar of a dashboard chart: a month, status or department and its figure.</summary>
public sealed record DashboardPointResponse(string Label, decimal Value);
