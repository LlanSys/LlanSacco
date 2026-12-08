using LS.SharedKernel.Dtos.Banking.FOSA;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.Banking.Ledger.Dtos;
using LS.SharedKernel.Features.Banking.Settings.Dtos;

namespace LS.UI.Blazor.Features.Banking.Contracts.Interfaces;

internal interface IBankingOperationsService
{
    Task<AppResponse<BankingSettingsDto>> GetSettingsAsync();
    Task<AppResponse<bool>> SaveSettingsAsync(BankingSettingsDto settings);

    Task<AppResponse<TellerDeskResponse>> GetTellerDeskAsync();
    Task<AppResponse<Guid>> CreateTillAsync(CreateTillRequest request);
    Task<AppResponse<Guid>> CreateVaultAsync(CreateVaultRequest request);
    Task<AppResponse<bool>> OpenTillAsync(OpenTillRequest request);
    Task<AppResponse<Guid>> CloseTillAsync(CloseTillRequest request);
    Task<AppResponse<bool>> ReturnToVaultAsync(VaultTransferRequest request);
    Task<AppResponse<bool>> MoveCashAsync(MoveCashRequest request);

    Task<AppResponse<List<FosaAccountResponse>>> GetFosaAccountsAsync(Guid memberId);
    Task<AppResponse<Guid>> OpenFosaAccountAsync(OpenFosaAccountRequest request);
    Task<AppResponse<bool>> PostCounterCashAsync(OtcTransactionRequest request);

    Task<AppResponse<List<PastTransactionsResponse>>> GetPastTransactionsAsync(DateTimeOffset from);
    Task<AppResponse<int>> PostPastTransactionsAsync(DateTimeOffset from);
}
