using LS.SharedKernel.Dtos.Common;
using System.Threading;
using System.Threading.Tasks;

namespace LS.Application.Features.Shared.Payments.Contracts.Interfaces;

public interface IMpesaC2BService
{
    /// <summary>True when <paramref name="shortCode"/> is the current workspace's own PayBill.</summary>
    bool IsPaidToThisWorkspace(string? shortCode);

    Task<AppResponse<string>> RegisterUrlsAsync(CancellationToken cancellationToken = default);
    Task<AppResponse<string>> SimulatePaymentAsync(decimal amount, string phoneNumber, string billRefNumber, CancellationToken cancellationToken = default);
}
