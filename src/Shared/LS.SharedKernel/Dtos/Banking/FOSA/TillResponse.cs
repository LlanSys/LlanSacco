namespace LS.SharedKernel.Dtos.Banking.FOSA;

public sealed record TillResponse(Guid Id, string Name, decimal CurrentBalance, decimal MaxLimit, string Status, Guid? TellerUserId);
