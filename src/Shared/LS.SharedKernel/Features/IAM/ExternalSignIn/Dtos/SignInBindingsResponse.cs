namespace LS.SharedKernel.Features.IAM.ExternalSignIn.Dtos;

public sealed record SignInBindingsResponse(
    IReadOnlyList<SignInBindingResponse> Bindings,
    IReadOnlyList<SignInBindingRequestResponse> PendingRequests);
