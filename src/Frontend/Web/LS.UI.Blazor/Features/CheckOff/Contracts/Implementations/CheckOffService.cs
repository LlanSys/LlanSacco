using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.CheckOff.Dtos;
using LS.SharedKernel.Features.Membership.Dtos;
using LS.UI.Blazor.Features.CheckOff.Contracts.Interfaces;
using LS.UI.Blazor.Features.Shared.BackendApi.Contracts.Interfaces;

namespace LS.UI.Blazor.Features.CheckOff.Contracts.Implementations;

internal sealed class CheckOffService(IBackendApiClient apiClient) : ICheckOffService
{
    private const string BaseUrl = "api/checkoff";

    public Task<AppResponse<List<EmployerResponse>>> GetEmployersAsync()
        => apiClient.SendAsync<List<EmployerResponse>>(HttpMethod.Get, $"{BaseUrl}/employers");

    public Task<AppResponse<List<CheckoffBatchResponse>>> GetBatchesAsync()
        => apiClient.SendAsync<List<CheckoffBatchResponse>>(HttpMethod.Get, $"{BaseUrl}/batches");

    public Task<AppResponse<CheckoffBatchDetailsResponse>> GetBatchDetailsAsync(Guid batchId)
        => apiClient.SendAsync<CheckoffBatchDetailsResponse>(HttpMethod.Get, $"{BaseUrl}/batches/{batchId}");

    public Task<AppResponse<Guid>> UploadBatchAsync(UploadCheckoffBatchRequest request)
        => apiClient.SendAsync<Guid>(HttpMethod.Post, $"{BaseUrl}/batches/upload", request);

    public Task<AppResponse<bool>> ValidateBatchAsync(Guid batchId)
        => apiClient.SendAsync<bool>(HttpMethod.Post, $"{BaseUrl}/batches/{batchId}/validate");

    public Task<AppResponse<bool>> PostBatchAsync(Guid batchId)
        => apiClient.SendAsync<bool>(HttpMethod.Post, $"{BaseUrl}/batches/{batchId}/post");

    public Task<AppResponse<EmployerDetailsResponse>> GetEmployerAsync(Guid employerId)
        => apiClient.SendAsync<EmployerDetailsResponse>(HttpMethod.Get, $"{BaseUrl}/employers/{employerId}");

    public Task<AppResponse<Guid>> RegisterEmployerAsync(EmployerRequest request)
        => apiClient.SendAsync<Guid>(HttpMethod.Post, $"{BaseUrl}/employers", request);

    public Task<AppResponse<bool>> UpdateEmployerAsync(Guid employerId, EmployerRequest request)
        => apiClient.SendAsync<bool>(HttpMethod.Put, $"{BaseUrl}/employers/{employerId}", request);

    public Task<AppResponse<Guid>> LinkMemberAsync(Guid employerId, LinkMemberRequest request)
        => apiClient.SendAsync<Guid>(HttpMethod.Post, $"{BaseUrl}/employers/{employerId}/members", request);

    public Task<AppResponse<Guid>> RecordPaymentAsync(Guid employerId, EmployerPaymentRequest request)
        => apiClient.SendAsync<Guid>(HttpMethod.Post, $"{BaseUrl}/employers/{employerId}/payments", request);

    public Task<AppResponse<bool>> EndEmploymentAsync(Guid employmentId)
        => apiClient.SendAsync<bool>(HttpMethod.Delete, $"{BaseUrl}/employments/{employmentId}");

    public Task<AppResponse<bool>> SetInstructionAsync(Guid employmentId, CheckoffInstructionRequest request)
        => apiClient.SendAsync<bool>(HttpMethod.Put, $"{BaseUrl}/employments/{employmentId}/instruction", request);

    public Task<AppResponse<bool>> CancelBatchAsync(Guid batchId)
        => apiClient.SendAsync<bool>(HttpMethod.Post, $"{BaseUrl}/batches/{batchId}/cancel");

    public Task<AppResponse<bool>> RetryBatchAsync(Guid batchId)
        => apiClient.SendAsync<bool>(HttpMethod.Post, $"{BaseUrl}/batches/{batchId}/retry");

    public Task<AppResponse<bool>> LeaveOutLineAsync(Guid batchId, Guid rowId)
        => apiClient.SendAsync<bool>(HttpMethod.Post, $"{BaseUrl}/batches/{batchId}/rows/{rowId}/leave-out");

    public Task<AppResponse<List<MemberOptionResponse>>> FindMembersAsync(string search, CancellationToken cancellationToken)
        => apiClient.SendAsync<List<MemberOptionResponse>>(
            HttpMethod.Get, $"{BaseUrl}/member-options?search={Uri.EscapeDataString(search)}", cancellationToken: cancellationToken);
}
