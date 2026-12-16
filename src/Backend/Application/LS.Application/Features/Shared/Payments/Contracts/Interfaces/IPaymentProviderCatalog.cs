using LS.SharedKernel.Features.Shared.Payments.Dtos;

namespace LS.Application.Features.Shared.Payments.Contracts.Interfaces;

public interface IPaymentProviderCatalog
{
    IReadOnlyCollection<PaymentProviderCapabilityResponse> GetCapabilities();

    /// <summary>True when a request for this provider, or for none, is paid through M-Pesa.</summary>
    bool IsMpesa(string? requestedProvider);
}
