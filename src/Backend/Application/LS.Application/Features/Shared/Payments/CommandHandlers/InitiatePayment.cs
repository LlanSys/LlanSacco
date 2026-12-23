using LS.Application.Features.Shared.Payments.Contracts.Interfaces;
using LS.Domain.Features.Shared.Contracts;
using LS.Domain.Features.Shared.Payments.Entities;
using LS.Domain.Features.Shared.Payments.Enums;
using LS.Domain.Shared.Contracts.Common;
using LS.Domain.Shared.ValueObjects;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Dtos.Utilities;
using LS.SharedKernel.Features.Shared.Payments.Dtos;
using MediatR;
using System.Globalization;
using LS.Application.Contracts.Interfaces.Common;

namespace LS.Application.Features.Shared.Payments.CommandHandlers;

public sealed record InitiatePaymentCommand(PaymentInitiationRequest Request) : IRequest<AppResponse<PaymentInitiationResponse>>, INoCacheInvalidation;

internal sealed class InitiatePaymentCommandHandler(
    IPaymentGateway paymentGateway,
    IPaymentProviderCatalog providerCatalog,
    ISharedUnitOfWork sharedUnitOfWork,
    IWriteConflicts writeConflicts)
    : IRequestHandler<InitiatePaymentCommand, AppResponse<PaymentInitiationResponse>>
{
    public async Task<AppResponse<PaymentInitiationResponse>> Handle(
        InitiatePaymentCommand request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var req = request.Request;
        var provider = req.Provider ?? "Unknown";
        var isMpesa = providerCatalog.IsMpesa(req.Provider);

        // M-Pesa moves whole shillings only. A rounded amount would not match the confirmation that comes back.
        if (isMpesa && (req.Amount != decimal.Truncate(req.Amount)
            || !string.Equals(req.Currency, "KES", StringComparison.OrdinalIgnoreCase)))
        {
            return AppResponses.Failure<PaymentInitiationResponse>(
                AppError.BusinessRule("M-Pesa payments must be in whole Kenyan shillings."));
        }

        var idempotencyKey = string.IsNullOrWhiteSpace(req.IdempotencyKey)
            ? null
            : req.IdempotencyKey.Trim();

        if (idempotencyKey is not null)
        {
            var existingRecord = await sharedUnitOfWork.PaymentRecordRepository
                .FirstOrDefaultAsync(record => record.IdempotencyKey == idempotencyKey, cancellationToken)
                .ConfigureAwait(false);

            if (existingRecord is not null)
            {
                return Replay(existingRecord, req, provider);
            }
        }

        var providerPrefix = provider.Length >= 3 ? provider[..3].ToUpperInvariant() : provider.ToUpperInvariant();
        var paymentId = Guid.CreateVersion7();

        // Extract a human-readable, collision-resistant reference using the current date and the Guid's entropy
        // Format example: BT-STR-USD-260709-A1B2C3
        var timestamp = DateTimeOffset.UtcNow.ToString("yyMMdd", CultureInfo.InvariantCulture);
        var uniqueSuffix = paymentId.ToString("N")[^6..].ToUpperInvariant();
        // M-Pesa takes at most 12 letters and digits and repeats them in its confirmation, which is matched on them.
        var customerReference = isMpesa
            ? $"BT{paymentId.ToString("N")[^10..].ToUpperInvariant()}"
            : $"BT-{providerPrefix}-{req.Currency}-{timestamp}-{uniqueSuffix}";

        var money = new Money(request.Request.Amount, request.Request.Currency);
        var paymentRecord = new PaymentRecord(

            id: paymentId,
            amount: money,
            description: request.Request.Description,
            customerReference: customerReference,
            provider: provider,
            idempotencyKey: idempotencyKey)
        {
            // CreatedBy is populated by the audit interceptor in SharedDBContext.SaveChangesAsync
            // via ICurrentActorProvider; defaults to "System" for unauthenticated flows.
            CreatedBy = string.Empty
        };

        // First, persist the initial payment record to ensure we have a reference.
        await sharedUnitOfWork.PaymentRecordRepository.CreateAsync(paymentRecord, cancellationToken).ConfigureAwait(false);

        try
        {
            await sharedUnitOfWork.CompleteAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (idempotencyKey is not null && writeConflicts.IsConflict(exception))
        {
            // Another copy of this submission was saved first, and that one asks the provider.
            var savedFirst = await sharedUnitOfWork.PaymentRecordRepository
                .FirstOrDefaultAsync(record => record.IdempotencyKey == idempotencyKey, cancellationToken)
                .ConfigureAwait(false);

            if (savedFirst is null)
            {
                throw;
            }

            return Replay(savedFirst, req, provider);
        }

        // From here the payment goes on even if the caller disconnects: a prompt cannot be taken back, and a retry of
        // the same submission is answered from what is saved below. The gateway's own timeouts still apply.
        var initiatePaymentResult = await paymentGateway
            .InitiateAsync(paymentRecord, request.Request, CancellationToken.None)
            .ConfigureAwait(false);

        var saved = await SaveAnswerAsync(paymentId, initiatePaymentResult).ConfigureAwait(false);

        // The provider's report can arrive before its answer, or instead of it. What it says is what happened.
        return !initiatePaymentResult.IsSuccess && saved.Status == PaymentStatus.Success
            ? Replay(saved, req, provider)
            : initiatePaymentResult;
    }

    private Task<PaymentRecord> SaveAnswerAsync(Guid paymentId, AppResponse<PaymentInitiationResponse> answer) =>
        sharedUnitOfWork.ExecuteInTransactionWithRetryAsync(
            async () =>
            {
                // Read again on each attempt: the provider's report may have settled the payment first.
                var payment = await sharedUnitOfWork.PaymentRecordRepository
                    .FindByIdAsync(paymentId, CancellationToken.None)
                    .ConfigureAwait(false)
                    ?? throw new InvalidOperationException($"Payment {paymentId} is missing.");

                if (answer.IsSuccess)
                {
                    payment.SetCheckoutUrl(answer.Data?.CheckoutUrl);
                    payment.SetProviderReference(answer.Data?.PaymentReference);
                }
                else
                {
                    var unconfirmed = string.Equals(answer.Error?.Code, ErrorCodes.PaymentUnconfirmed, StringComparison.Ordinal);
                    payment.UpdateStatus(unconfirmed ? PaymentStatus.Unconfirmed : PaymentStatus.Failed, statusMessage: answer.Message);
                }

                return payment;
            },
            cancellationToken: CancellationToken.None);

    /// <summary>
    /// Answers a submission that was already saved from what became of it, and never asks the provider again. Only a
    /// payment the provider accepted counts as started.
    /// </summary>
    private static AppResponse<PaymentInitiationResponse> Replay(
        PaymentRecord record, PaymentInitiationRequest request, string provider)
    {
        if (!IsMatchingRequest(record, request, provider))
        {
            return AppResponses.Failure<PaymentInitiationResponse>(
                "The idempotency key has already been used for a different payment request.");
        }

        if (record.Status is PaymentStatus.Failed or PaymentStatus.Cancelled or PaymentStatus.Refunded)
        {
            return AppResponses.Failure<PaymentInitiationResponse>(
                "This payment was not completed. Check the payment history before starting a new one.");
        }

        // The provider's answer was never saved: it is still being asked, or the API stopped while asking.
        if (record.Status != PaymentStatus.Success && string.IsNullOrWhiteSpace(record.ProviderReference))
        {
            return AppResponses.Conflict<PaymentInitiationResponse>(
                "This payment is not confirmed yet. Check the payment history before starting a new one.");
        }

        return AppResponses.Success(
            "The existing payment request was returned.",
            new PaymentInitiationResponse(
                record.Provider,
                record.ProviderReference ?? record.CustomerReference,
                record.CheckoutUrl ?? string.Empty,
                record.Status.ToString()));
    }

    private static bool IsMatchingRequest(
        PaymentRecord record,
        PaymentInitiationRequest request,
        string provider) =>
        record.Amount.Amount == request.Amount &&
        string.Equals(record.Amount.Currency, request.Currency, StringComparison.OrdinalIgnoreCase) &&
        string.Equals(record.Provider, provider, StringComparison.OrdinalIgnoreCase) &&
        string.Equals(record.Description, request.Description, StringComparison.Ordinal);
}
