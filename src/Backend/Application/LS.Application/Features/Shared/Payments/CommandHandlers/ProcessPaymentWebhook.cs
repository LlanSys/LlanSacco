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
    IWebhookWorkspace webhookWorkspace,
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
            cancellationToken)
            .ConfigureAwait(false);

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

        // Stripe sends every workspace's events to one address, so the signed event says whose payment it is.
        if (data.WorkspaceId is { } workspaceId
            && !await webhookWorkspace.EnterAsync(workspaceId, cancellationToken).ConfigureAwait(false))
        {
            return AppResponses.Failure<PaymentWebhookVerificationResponse>(
                AppError.NotFound("The payment's workspace is unavailable."));
        }

        var status = ReportedStatus(data);

        // Read again on each attempt: the reconciliation worker or a repeated webhook may save first.
        var found = await sharedUnitOfWork.ExecuteInTransactionWithRetryAsync(
            async () =>
            {
                var paymentRecord = await sharedUnitOfWork.PaymentRecordRepository
                    .FirstOrDefaultAsync(r => r.CustomerReference == data.CustomerReference, cancellationToken)
                    .ConfigureAwait(false);

                if (paymentRecord is null)
                {
                    return false;
                }

                if (status is { } reported && paymentRecord.UpdateStatus(reported, data.PaymentReference))
                {
                    await sharedUnitOfWork.PaymentRecordRepository.UpdateAsync(paymentRecord, cancellationToken).ConfigureAwait(false);
                }

                return true;
            },
            cancellationToken: cancellationToken)
            .ConfigureAwait(false);

        if (!found)
        {
            return AppResponses.Failure<PaymentWebhookVerificationResponse>(
                $"Payment record not found for customer reference: {data.CustomerReference}");
        }

        return AppResponses.Success("Webhook processed successfully.", data);
    }

    /// <summary>
    /// The status the event reports, or null when it settles nothing. A completed checkout can still be unpaid: delayed
    /// payment methods report the outcome later, in one of the async events.
    /// </summary>
    private static PaymentStatus? ReportedStatus(PaymentWebhookVerificationResponse data) => data.EventType switch
    {
        "checkout.session.completed" when !string.Equals(data.Status, "unpaid", StringComparison.OrdinalIgnoreCase) => PaymentStatus.Success,
        "checkout.session.async_payment_succeeded" => PaymentStatus.Success,
        "checkout.session.async_payment_failed" => PaymentStatus.Failed,
        _ => null
    };
}
