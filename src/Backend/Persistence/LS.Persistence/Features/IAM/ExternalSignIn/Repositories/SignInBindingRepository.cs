using LS.Domain.Features.IAM.ExternalSignIn.Contracts.Repositories;
using LS.Domain.Features.IAM.ExternalSignIn.Entities;
using LS.Persistence.Common.Repositories;
using LS.Persistence.Features.IAM.DataContext;

namespace LS.Persistence.Features.IAM.ExternalSignIn.Repositories;

internal sealed class SignInBindingRepository(IamDBContext context)
    : Repository<WorkspaceSignInBinding>(context), ISignInBindingRepository;
