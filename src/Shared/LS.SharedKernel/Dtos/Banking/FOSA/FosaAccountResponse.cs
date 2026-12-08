namespace LS.SharedKernel.Dtos.Banking.FOSA;

public sealed record FosaAccountResponse(Guid Id, string AccountNumber, decimal Balance, bool IsActive);
