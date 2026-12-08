namespace LS.SharedKernel.Dtos.Banking.FOSA;

public sealed record VaultResponse(Guid Id, string Name, decimal CurrentBalance);
