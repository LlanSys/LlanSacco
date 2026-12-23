using LS.Application.Contracts.Interfaces.Common;
using LS.Application.Utilities;
using LS.Domain.Features.Shared.Payments.Entities;
using LS.Domain.Features.Shared.Payments.Enums;
using LS.Domain.Shared.Contracts.Common;
using LS.SharedKernel.Dtos.Common;
using MediatR;
using Microsoft.Extensions.Logging;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace LS.Application.Features.Shared.Payments.CommandHandlers.Mpesa;

/// <param name="Payload">What M-Pesa sent.</param>
/// <param name="PaymentId">The payment named in the callback address; null for prompts sent before addresses named one.</param>
public sealed record ProcessMpesaStkCallbackCommand(JsonElement Payload, Guid? PaymentId = null) : IRequest<AppResponse<string>>, INoCacheInvalidation;

internal sealed class ProcessMpesaStkCallbackCommandHandler(
    ISharedUnitOfWork sharedUnitOfWork,
    IWriteConflicts writeConflicts,
    ILogger<ProcessMpesaStkCallbackCommandHandler> logger) : IRequestHandler<ProcessMpesaStkCallbackCommand, AppResponse<string>>
{
    public async Task<AppResponse<string>> Handle(ProcessMpesaStkCallbackCommand request, CancellationToken cancellationToken)
    {
        try
        {
            if (!request.Payload.TryGetProperty("Body", out var bodyEl) ||
                !bodyEl.TryGetProperty("stkCallback", out var stkCallbackEl))
            {
                LogDefinitions.LogMpesaStkInvalidPayload(logger);
                return AppResponses.Failure<string>("Invalid M-Pesa STK callback payload.");
            }

            var checkoutRequestId = stkCallbackEl.TryGetProperty("CheckoutRequestID", out var checkoutIdEl) ? checkoutIdEl.GetString() : null;
            var resultCode = stkCallbackEl.TryGetProperty("ResultCode", out var resultCodeEl) ? resultCodeEl.GetInt32() : -1;
            var resultDesc = stkCallbackEl.TryGetProperty("ResultDesc", out var resultDescEl) ? resultDescEl.GetString() : null;

            if (string.IsNullOrWhiteSpace(checkoutRequestId))
            {
                LogDefinitions.LogMpesaStkInvalidPayload(logger);
                return AppResponses.Failure<string>("CheckoutRequestID is missing.");
            }

            var status = resultCode switch
            {
                0 => PaymentStatus.Success,
                1032 => PaymentStatus.Cancelled,
                _ => PaymentStatus.Failed
            };

            var receipt = status == PaymentStatus.Success ? ReadReceipt(stkCallbackEl) : null;
            bool found;

            try
            {
                found = await RecordAsync(checkoutRequestId, request.PaymentId, status, resultDesc, receipt, cancellationToken).ConfigureAwait(false);
            }
            catch (Exception ex) when (writeConflicts.IsConflict(ex))
            {
                // The C2B confirmation of the same payment took the receipt first: record this against what was saved.
                found = await RecordAsync(checkoutRequestId, request.PaymentId, status, resultDesc, receipt, cancellationToken).ConfigureAwait(false);
            }

            if (!found)
            {
                LogDefinitions.LogMpesaStkUnknownCheckoutRequestId(logger, checkoutRequestId);
                return AppResponses.Failure<string>("Payment record not found.");
            }

            LogDefinitions.LogMpesaStkCallbackProcessed(logger, checkoutRequestId, resultCode);

            return AppResponses.Success("STK callback processed successfully.");
        }
        catch (Exception ex)
        {
            LogDefinitions.LogMpesaStkCallbackProcessingError(logger, ex);
            return AppResponses.Failure<string>("An error occurred while processing the callback.");
        }
    }

    /// <summary>Returns false when the report is about no payment here.</summary>
    private Task<bool> RecordAsync(
        string checkoutRequestId,
        Guid? paymentId,
        PaymentStatus status,
        string? resultDesc,
        string? receipt,
        CancellationToken cancellationToken) =>
        sharedUnitOfWork.ExecuteInTransactionWithRetryAsync(
            async () =>
            {
                // Read again on each attempt: the reconciliation worker or a repeated callback may save first.
                var payments = sharedUnitOfWork.PaymentRecordRepository;
                var adopted = false;
                var payment = await payments
                    .FirstOrDefaultAsync(x => x.ProviderReference == checkoutRequestId, cancellationToken)
                    .ConfigureAwait(false);

                if (payment is null && paymentId is not null)
                {
                    // M-Pesa's answer to the prompt, with the checkout ID, has not been saved or was lost. The address names
                    // the payment. One that has a checkout of its own is never matched this way.
                    payment = await payments
                        .FirstOrDefaultAsync(x => x.Id == paymentId && x.ProviderReference == null, cancellationToken)
                        .ConfigureAwait(false);
                    payment?.SetProviderReference(checkoutRequestId);
                    adopted = payment is not null;
                }

                if (payment is null)
                {
                    return false;
                }

                var changed = receipt is not null && await TakeOverAsync(payment, receipt, resultDesc, cancellationToken).ConfigureAwait(false);

                if (!changed)
                {
                    changed = payment.UpdateStatus(status, statusMessage: resultDesc);
                    changed |= receipt is not null && payment.RecordReceipt(receipt);
                }

                if (changed || adopted)
                {
                    await payments.UpdateAsync(payment, cancellationToken).ConfigureAwait(false);
                }

                return true;
            },
            cancellationToken: cancellationToken);

    /// <summary>
    /// The C2B confirmation of this payment came first but could not be matched to it, so the money is on a record of its
    /// own. Moves the receipt here and removes that record: one payment, one record.
    /// </summary>
    private async Task<bool> TakeOverAsync(PaymentRecord payment, string receipt, string? resultDesc, CancellationToken cancellationToken)
    {
        if (payment.ProviderReceipt is not null || payment.Status is PaymentStatus.Failed or PaymentStatus.Cancelled)
        {
            return false;
        }

        var payments = sharedUnitOfWork.PaymentRecordRepository;
        var recorded = await payments.FirstOrDefaultAsync(x => x.ProviderReceipt == receipt, cancellationToken).ConfigureAwait(false);

        if (recorded is null)
        {
            return false;
        }

        // Saved first, inside the transaction: the receipt must be free before this payment can hold it.
        recorded.ReleaseReceipt();
        await payments.UpdateAsync(recorded, cancellationToken).ConfigureAwait(false);
        await payments.SoftDeleteAsync(recorded.Id, cancellationToken).ConfigureAwait(false);
        await sharedUnitOfWork.CompleteAsync(cancellationToken).ConfigureAwait(false);

        payment.CompleteWithRecordedReceipt(receipt, resultDesc);
        LogDefinitions.LogMpesaStkReceiptTakenOver(logger, receipt, payment.Id, recorded.Id);
        return true;
    }

    private static string? ReadReceipt(JsonElement stkCallback)
    {
        if (!stkCallback.TryGetProperty("CallbackMetadata", out var metadata)
            || metadata.ValueKind != JsonValueKind.Object
            || !metadata.TryGetProperty("Item", out var items)
            || items.ValueKind != JsonValueKind.Array)
        {
            return null;
        }

        foreach (var item in items.EnumerateArray())
        {
            if (item.TryGetProperty("Name", out var name)
                && name.ValueKind == JsonValueKind.String
                && string.Equals(name.GetString(), "MpesaReceiptNumber", StringComparison.Ordinal)
                && item.TryGetProperty("Value", out var value)
                && value.ValueKind == JsonValueKind.String
                && !string.IsNullOrWhiteSpace(value.GetString()))
            {
                return value.GetString()!.Trim();
            }
        }

        return null;
    }
}
