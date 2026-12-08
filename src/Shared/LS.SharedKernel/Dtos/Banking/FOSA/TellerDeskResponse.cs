namespace LS.SharedKernel.Dtos.Banking.FOSA;

public sealed record TellerDeskResponse(List<TillResponse> Tills, List<VaultResponse> Vaults);
