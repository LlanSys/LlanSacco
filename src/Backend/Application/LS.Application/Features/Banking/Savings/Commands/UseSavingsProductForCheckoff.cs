using LS.Application.Contracts.Interfaces.Common;
using LS.Domain.Features.Banking.Contracts;
using LS.Domain.Shared.Contracts.Common;
using LS.SharedKernel.Dtos.Common;
using MediatR;

namespace LS.Application.Features.Banking.Savings.Commands;

/// <summary>Sends payroll deductions for savings to this product instead of the one chosen before.</summary>
public sealed record UseSavingsProductForCheckoffCommand(Guid ProductId) : IRequest<AppResponse<bool>>, INoCacheInvalidation;

internal sealed class UseSavingsProductForCheckoffCommandHandler(IBankingUnitOfWork unitOfWork, ICurrentTenantProvider tenantProvider)
    : IRequestHandler<UseSavingsProductForCheckoffCommand, AppResponse<bool>>
{
    public Task<AppResponse<bool>> Handle(UseSavingsProductForCheckoffCommand command, CancellationToken cancellationToken) =>
        unitOfWork.ExecuteInTransactionWithRetryAsync(
            () => ChooseAsync(command.ProductId, cancellationToken),
            cancellationToken: cancellationToken,
            shouldCommit: response => response.IsSuccess);

    private async Task<AppResponse<bool>> ChooseAsync(Guid productId, CancellationToken cancellationToken)
    {
        var tenantId = tenantProvider.TenantId;
        var products = await unitOfWork.SavingsProductRepository
            .ListAsync(q => q.Where(p => p.TenantId == tenantId && (p.Id == productId || p.IsDefaultCheckoffTarget)), cancellationToken)
            .ConfigureAwait(false);

        if (products.Find(p => p.Id == productId) is not { } chosen)
        {
            return AppResponses.NotFound<bool>("Savings product not found.");
        }

        if (!chosen.IsActive)
        {
            return AppResponses.Failure<bool>(AppError.BusinessRule("Choose an active product."));
        }

        foreach (var product in products)
        {
            product.IsDefaultCheckoffTarget = product.Id == productId;
            await unitOfWork.SavingsProductRepository.UpdateAsync(product, cancellationToken).ConfigureAwait(false);
        }

        return AppResponses.Success($"{chosen.Name} now receives checkoff savings.", true);
    }
}
