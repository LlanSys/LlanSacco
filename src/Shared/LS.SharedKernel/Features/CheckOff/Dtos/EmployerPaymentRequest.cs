namespace LS.SharedKernel.Features.CheckOff.Dtos;

public sealed record EmployerPaymentRequest(decimal Amount, DateOnly PaidOn, string Reference);
