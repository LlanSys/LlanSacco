using LS.Application.Contracts.Interfaces.Common;
using LS.Application.Utilities;
using LS.Domain.Features.Shared.Payments.Enums;
using LS.SharedKernel.Dtos.Common;
using MediatR;
using Microsoft.Extensions.Logging;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace LS.Application.Features.Shared.Payments.CommandHandlers.Mpesa;

public sealed record ProcessMpesaStkCallbackCommand(JsonElement Payload) : IRequest<AppResponse<string>>, INoCacheInvalidation;

internal sealed class ProcessMpesaStkCallbackCommandHandler(
    ISharedUnitOfWork sharedUnitOfWork,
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

            // Read again on each attempt: the reconciliation worker or a repeated callback may save first.
            var found = await sharedUnitOfWork.ExecuteInTransactionWithRetryAsync(
                async () =>
                {
                    var paymentRecord = await sharedUnitOfWork.PaymentRecordRepository
                        .FirstOrDefaultAsync(x => x.ProviderReference == checkoutRequestId, cancellationToken)
                        .ConfigureAwait(false);

                    if (paymentRecord is null)
                    {
                        return false;
                    }

                    if (paymentRecord.UpdateStatus(status, statusMessage: resultDesc))
                    {
                        await sharedUnitOfWork.PaymentRecordRepository.UpdateAsync(paymentRecord, cancellationToken).ConfigureAwait(false);
                    }

                    return true;
                },
                cancellationToken: cancellationToken).ConfigureAwait(false);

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
}
