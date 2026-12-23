using LS.Application.Contracts.Interfaces.Common;
using LS.Application.Features.Shared.Payments.Contracts.Interfaces;
using LS.Application.Utilities;
using LS.Domain.Features.Shared.Payments.Entities;
using LS.Domain.Features.Shared.Payments.Enums;
using LS.Domain.Shared.Contracts.Common;
using LS.Domain.Shared.ValueObjects;
using LS.SharedKernel.Dtos.Common;
using MediatR;
using Microsoft.Extensions.Logging;
using System;
using System.Globalization;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace LS.Application.Features.Shared.Payments.CommandHandlers.Mpesa;

public sealed record ProcessMpesaC2BConfirmationCommand(JsonElement Payload) : IRequest<AppResponse<string>>, INoCacheInvalidation;

internal sealed class ProcessMpesaC2BConfirmationCommandHandler(
    ISharedUnitOfWork sharedUnitOfWork,
    IMpesaC2BService mpesa,
    IWriteConflicts writeConflicts,
    ILogger<ProcessMpesaC2BConfirmationCommandHandler> logger) : IRequestHandler<ProcessMpesaC2BConfirmationCommand, AppResponse<string>>
{
    private const string Currency = "KES";

    public async Task<AppResponse<string>> Handle(ProcessMpesaC2BConfirmationCommand request, CancellationToken cancellationToken)
    {
        try
        {
            var transId = GetStringValue(request.Payload, "TransID");
            var billRefNumber = GetStringValue(request.Payload, "BillRefNumber");
            var transAmount = GetStringValue(request.Payload, "TransAmount");

            if (string.IsNullOrWhiteSpace(transId) || string.IsNullOrWhiteSpace(transAmount))
            {
                LogDefinitions.LogMpesaC2bInvalidPayload(logger);
                return AppResponses.Failure<string>("Invalid C2B confirmation payload.");
            }

            // Each workspace has its own PayBill, so money paid to any other one is not this workspace's.
            if (!mpesa.IsPaidToThisWorkspace(GetStringValue(request.Payload, "BusinessShortCode")))
            {
                LogDefinitions.LogMpesaC2bWrongPayBill(logger, transId);
                return AppResponses.Failure<string>("The payment was not made to this workspace's PayBill.");
            }

            LogDefinitions.LogMpesaC2bConfirmationReceived(logger, transId, billRefNumber ?? "Unknown");

            if (!decimal.TryParse(transAmount, NumberStyles.Number, CultureInfo.InvariantCulture, out var amountValue))
            {
                amountValue = 0;
            }

            try
            {
                await RecordAsync(transId, billRefNumber, amountValue, cancellationToken).ConfigureAwait(false);
            }
            catch (Exception ex) when (writeConflicts.IsConflict(ex))
            {
                // Another report took the same reference or receipt first. M-Pesa is always told "accepted", so it will not
                // send this one again: record it now against what was saved.
                await RecordAsync(transId, billRefNumber, amountValue, cancellationToken).ConfigureAwait(false);
            }

            return AppResponses.Success("C2B confirmation processed successfully.");
        }
        catch (Exception ex)
        {
            LogDefinitions.LogMpesaC2bConfirmationError(logger, ex);
            return AppResponses.Failure<string>("An error occurred while processing the C2B confirmation.");
        }
    }

    private Task<bool> RecordAsync(string transId, string? billRefNumber, decimal amount, CancellationToken cancellationToken) =>
        sharedUnitOfWork.ExecuteInTransactionWithRetryAsync(
            async () =>
            {
                var payments = sharedUnitOfWork.PaymentRecordRepository;

                // M-Pesa repeats confirmations, and reports an STK payment in its callback too. Both carry this receipt.
                if (await payments.AnyAsync(
                    x => x.ProviderReceipt == transId || x.IdempotencyKey == transId || x.ProviderReference == transId,
                    cancellationToken)
                    .ConfigureAwait(false))
                {
                    return false;
                }

                // In C2B, the BillRefNumber is what the customer typed as the account number.
                var sameReference = string.IsNullOrWhiteSpace(billRefNumber)
                    ? null
                    : await payments.FirstOrDefaultAsync(x => x.CustomerReference == billRefNumber, cancellationToken).ConfigureAwait(false);

                // Only the full amount completes a payment that is waiting. One the reconciliation worker completed has no
                // receipt yet and gets this one. The provider reference stays: the STK callback looks for it.
                if (sameReference is { Status: PaymentStatus.Initiated or PaymentStatus.Unconfirmed or PaymentStatus.Success, ProviderReceipt: null }
                    && sameReference.Amount.Amount == amount
                    && string.Equals(sameReference.Amount.Currency, Currency, StringComparison.OrdinalIgnoreCase))
                {
                    sameReference.UpdateStatus(PaymentStatus.Success);
                    sameReference.RecordReceipt(transId);
                    await payments.UpdateAsync(sameReference, cancellationToken).ConfigureAwait(false);
                    return true;
                }

                // Money nobody asked for, for example sent straight to the PayBill. Customer references are unique, so a
                // reference already in use goes in the description and the transaction identifies the receipt.
                var referenceIsFree = !string.IsNullOrWhiteSpace(billRefNumber) && sameReference is null;
                var received = new PaymentRecord(
                    id: Guid.CreateVersion7(),
                    amount: new Money(amount, Currency),
                    description: sameReference is null ? "M-Pesa C2B Payment" : $"M-Pesa C2B Payment for {billRefNumber}",
                    customerReference: referenceIsFree ? billRefNumber! : transId,
                    provider: "Mpesa",
                    idempotencyKey: transId)
                {
                    CreatedBy = "MpesaC2BWebhook"
                };

                received.UpdateStatus(PaymentStatus.Success, transId);
                received.RecordReceipt(transId);
                await payments.CreateAsync(received, cancellationToken).ConfigureAwait(false);
                return true;
            },
            cancellationToken: cancellationToken);

    private static string? GetStringValue(JsonElement element, string propertyName)
    {
        if (element.TryGetProperty(propertyName, out var prop) ||
            element.TryGetProperty(propertyName.ToLowerInvariant(), out prop) ||
            element.TryGetProperty(char.ToLowerInvariant(propertyName[0]) + propertyName[1..], out prop))
        {
            return prop.ValueKind == JsonValueKind.String ? prop.GetString() : prop.GetRawText();
        }
        return null;
    }
}
