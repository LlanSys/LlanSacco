using LS.Domain.Features.IAM.ExternalSignIn.Entities;
using LS.Domain.Shared.Contracts.Repositories;

namespace LS.Domain.Features.IAM.ExternalSignIn.Contracts.Repositories;

public interface ISignInBindingRequestRepository : IRepository<SignInBindingRequest>;
