using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.CheckOff.Dtos;
using LS.SharedKernel.Features.Membership.Dtos;

namespace LS.UI.Blazor.Features.CheckOff.Contracts.Interfaces;

internal interface ICheckOffService
{
    Task<AppResponse<List<EmployerResponse>>> GetEmployersAsync();
    Task<AppResponse<List<CheckoffBatchResponse>>> GetBatchesAsync();
    Task<AppResponse<CheckoffBatchDetailsResponse>> GetBatchDetailsAsync(Guid batchId);
    Task<AppResponse<Guid>> UploadBatchAsync(UploadCheckoffBatchRequest request);
    Task<AppResponse<bool>> ValidateBatchAsync(Guid batchId);
    Task<AppResponse<bool>> PostBatchAsync(Guid batchId);
    Task<AppResponse<EmployerDetailsResponse>> GetEmployerAsync(Guid employerId);
    Task<AppResponse<Guid>> RegisterEmployerAsync(EmployerRequest request);
    Task<AppResponse<bool>> UpdateEmployerAsync(Guid employerId, EmployerRequest request);
    Task<AppResponse<Guid>> LinkMemberAsync(Guid employerId, LinkMemberRequest request);
    Task<AppResponse<Guid>> RecordPaymentAsync(Guid employerId, EmployerPaymentRequest request);
    Task<AppResponse<bool>> EndEmploymentAsync(Guid employmentId);
    Task<AppResponse<bool>> SetInstructionAsync(Guid employmentId, CheckoffInstructionRequest request);
    Task<AppResponse<bool>> CancelBatchAsync(Guid batchId);
    Task<AppResponse<bool>> RetryBatchAsync(Guid batchId);
    Task<AppResponse<bool>> LeaveOutLineAsync(Guid batchId, Guid rowId);
    Task<AppResponse<List<CheckoffReversibleLineResponse>>> GetReversibleLinesAsync(Guid batchId);
    Task<AppResponse<Guid>> RequestReversalAsync(Guid batchId, CheckoffReversalRequest request);
    Task<AppResponse<Guid>> RequestPaymentReversalAsync(Guid paymentId, CheckoffReasonRequest request);
    Task<AppResponse<PagedResponse<CheckoffReversalResponse, Guid>>> GetReversalsAsync(CheckoffReversalsRequest request);
    Task<AppResponse<List<CheckoffReversalLineResponse>>> GetReversalLinesAsync(Guid reversalId);
    Task<AppResponse<bool>> ApproveReversalAsync(Guid reversalId);
    Task<AppResponse<bool>> RejectReversalAsync(Guid reversalId, CheckoffReasonRequest request);
    Task<AppResponse<bool>> RetryReversalAsync(Guid reversalId);
    Task<AppResponse<bool>> WithdrawReversalAsync(Guid reversalId, CheckoffReasonRequest request);
    Task<AppResponse<List<MemberOptionResponse>>> FindMembersAsync(string search, CancellationToken cancellationToken);
}
