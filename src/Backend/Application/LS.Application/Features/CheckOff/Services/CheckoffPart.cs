using LS.Application.Features.Accounting.Contracts;

namespace LS.Application.Features.CheckOff.Services;

/// <summary>One payment a line was posted as.</summary>
/// <param name="Title">What it paid, as people read it.</param>
internal sealed record CheckoffPart(string Reference, string Title, bool IsLoan, CheckoffPaymentCheck Check);
