using LS.Application.Features.Shared.Payments.CommandHandlers.Mpesa;
using LS.Application.Features.Shared.Payments.Contracts.Interfaces;
using LS.Domain.Features.Shared.Contracts;
using LS.Domain.Features.Shared.Payments.Enums;
using LS.Domain.Features.Shared.Payments.Events;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.Shared.Payments.Dtos;
using MediatR;
using LS.Application.Contracts.Interfaces.Common;

namespace LS.Application.Features.Shared.Payments.CommandHandlers;

public sealed record ProcessPaymentWebhookCommand(
    string Provider,
    string Payload,
    string SignatureHeader) : IRequest<AppResponse<PaymentWebhookVerificationResponse>>, INoCacheInvalidation;

internal sealed class ProcessPaymentWebhookCommandHandler(
    IPaymentWebhookVerifier paymentWebhookVerifier,
    ISharedUnitOfWork sharedUnitOfWork)
    : IRequestHandler<ProcessPaymentWebhookCommand, AppResponse<PaymentWebhookVerificationResponse>> //ProcessMpesaStkCallbackCommand
{
    public async Task<AppResponse<PaymentWebhookVerificationResponse>> Handle(
        ProcessPaymentWebhookCommand request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var verificationResult = await paymentWebhookVerifier.VerifyAsync(
            request.Provider,
            request.Payload,
            request.SignatureHeader,
            cancellationToken).ConfigureAwait(false);

        if (!verificationResult.IsSuccess || verificationResult.Data is null)
        {
            return verificationResult;
        }

        var data = verificationResult.Data;

        // Skip processing if there is no customer reference to link to the DB record.
        if (string.IsNullOrWhiteSpace(data.CustomerReference))
        {
            return AppResponses.Success("Webhook verified, but no customer reference was found.", data);
        }

        var paymentRecord = await sharedUnitOfWork.PaymentRecordRepository
            .FirstOrDefaultAsync(r => r.CustomerReference == data.CustomerReference, cancellationToken)
            .ConfigureAwait(false);

        if (paymentRecord is null)
        {
            return AppResponses.Failure<PaymentWebhookVerificationResponse>(
                $"Payment record not found for customer reference: {data.CustomerReference}");
        }

        if (string.Equals(data.EventType, "checkout.session.completed", StringComparison.OrdinalIgnoreCase))
        {
            paymentRecord.UpdateStatus(PaymentStatus.Success, data.PaymentReference);
            await sharedUnitOfWork.CompleteAsync(cancellationToken).ConfigureAwait(false);
        }
        else if (string.Equals(data.EventType, "checkout.session.async_payment_failed", StringComparison.OrdinalIgnoreCase))
        {
            paymentRecord.UpdateStatus(PaymentStatus.Failed, data.PaymentReference);
            await sharedUnitOfWork.CompleteAsync(cancellationToken).ConfigureAwait(false);
        }

        return AppResponses.Success("Webhook processed successfully.", data);
    }
}
