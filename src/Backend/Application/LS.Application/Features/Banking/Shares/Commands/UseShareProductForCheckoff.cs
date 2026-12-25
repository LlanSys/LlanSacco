using LS.Application.Contracts.Interfaces.Common;
using LS.Domain.Features.Banking.Contracts;
using LS.Domain.Shared.Contracts.Common;
using LS.SharedKernel.Dtos.Common;
using MediatR;

namespace LS.Application.Features.Banking.Shares.Commands;

/// <summary>Sends payroll deductions for shares to this product instead of the one chosen before.</summary>
public sealed record UseShareProductForCheckoffCommand(Guid ProductId) : IRequest<AppResponse<bool>>, INoCacheInvalidation;

internal sealed class UseShareProductForCheckoffCommandHandler(IBankingUnitOfWork unitOfWork, ICurrentTenantProvider tenantProvider)
    : IRequestHandler<UseShareProductForCheckoffCommand, AppResponse<bool>>
{
    public Task<AppResponse<bool>> Handle(UseShareProductForCheckoffCommand command, CancellationToken cancellationToken) =>
        unitOfWork.ExecuteInTransactionWithRetryAsync(
            () => ChooseAsync(command.ProductId, cancellationToken),
            cancellationToken: cancellationToken,
            shouldCommit: response => response.IsSuccess);

    private async Task<AppResponse<bool>> ChooseAsync(Guid productId, CancellationToken cancellationToken)
    {
        var tenantId = tenantProvider.TenantId;
        var products = await unitOfWork.ShareProductRepository
            .ListAsync(q => q.Where(p => p.TenantId == tenantId && (p.Id == productId || p.IsDefaultCheckoffTarget)), cancellationToken)
            .ConfigureAwait(false);

        if (products.Find(p => p.Id == productId) is not { } chosen)
        {
            return AppResponses.NotFound<bool>("Share product not found.");
        }

        if (!chosen.IsActive)
        {
            return AppResponses.Failure<bool>(AppError.BusinessRule("Choose an active product."));
        }

        foreach (var product in products)
        {
            product.IsDefaultCheckoffTarget = product.Id == productId;
            await unitOfWork.ShareProductRepository.UpdateAsync(product, cancellationToken).ConfigureAwait(false);
        }

        return AppResponses.Success($"{chosen.Name} now receives checkoff shares.", true);
    }
}
