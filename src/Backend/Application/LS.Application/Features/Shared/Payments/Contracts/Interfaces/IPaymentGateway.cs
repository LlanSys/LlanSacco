using LS.Domain.Features.Shared.Payments.Entities;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Dtos.Utilities;
using LS.SharedKernel.Features.Shared.Payments.Dtos;

namespace LS.Application.Features.Shared.Payments.Contracts.Interfaces;

public interface IPaymentGateway
{
    /// <summary>
    /// Asks the provider to start the payment. A failure with <see cref="ErrorCodes.PaymentUnconfirmed"/> means that the
    /// provider may have started it; any other failure means that it did not.
    /// </summary>
    Task<AppResponse<PaymentInitiationResponse>> InitiateAsync(
        PaymentRecord record,
        PaymentInitiationRequest request,
        CancellationToken cancellationToken = default);

    Task<AppResponse<PaymentStatusResponse>> GetStatusAsync(
        string paymentReference,
        string? provider = null,
        CancellationToken cancellationToken = default);
}
