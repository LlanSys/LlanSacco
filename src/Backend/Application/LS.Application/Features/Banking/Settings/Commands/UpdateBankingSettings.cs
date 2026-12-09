using LS.Application.Contracts.Interfaces.Common;
using LS.Application.Features.Accounting.Contracts.Interfaces;
using LS.Domain.Features.Banking.Contracts;
using LS.Domain.Features.Banking.Dividends.Enums;
using LS.Domain.Features.Banking.Savings.Enums;
using LS.Domain.Features.Banking.Settings.Entities;
using LS.Domain.Shared.Contracts.Common;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.Banking.Settings.Dtos;
using MediatR;

namespace LS.Application.Features.Banking.Settings.Commands;

public sealed record UpdateBankingSettingsCommand(BankingSettingsDto Settings) : IRequest<AppResponse<bool>>, INoCacheInvalidation;

internal sealed class UpdateBankingSettingsCommandHandler(
    IBankingUnitOfWork unitOfWork,
    ICurrentTenantProvider tenantProvider,
    ICurrentActorProvider actorProvider,
    ILedgerLocks ledgerLocks) : IRequestHandler<UpdateBankingSettingsCommand, AppResponse<bool>>
{
    public async Task<AppResponse<bool>> Handle(UpdateBankingSettingsCommand command, CancellationToken cancellationToken)
    {
        var tenantId = tenantProvider.TenantId;

        if (tenantId == Guid.Empty)
        {
            return AppResponses.Failure<bool>(AppError.Forbidden("A tenant is required."));
        }

        var saved = await unitOfWork.BankingSettingsRepository
            .FirstOrDefaultAsync(s => s.TenantId == tenantId, cancellationToken)
            .ConfigureAwait(false);

        var settings = saved ?? new BankingSettings { TenantId = tenantId, CreatedBy = actorProvider.ActorId };

        // Moving the year end after a year is settled would pay some days twice or not at all.
        if (settings.FinancialYearEndMonth != command.Settings.FinancialYearEndMonth
            && await unitOfWork.SavingsInterestRunRepository
                .AnyAsync(r => r.TenantId == tenantId && r.Status != SavingsInterestRunStatus.Cancelled, cancellationToken)
                .ConfigureAwait(false))
        {
            return AppResponses.Failure<bool>(
                AppError.BusinessRule("The financial year cannot change once yearly interest has been prepared."));
        }

        if (settings.FinancialYearEndMonth != command.Settings.FinancialYearEndMonth
            && await unitOfWork.DividendRunRepository
                .AnyAsync(r => r.TenantId == tenantId && r.Status != DividendRunStatus.Cancelled, cancellationToken)
                .ConfigureAwait(false))
        {
            return AppResponses.Failure<bool>(AppError.BusinessRule("The financial year cannot change once a dividend has been prepared."));
        }

        if (settings.FinancialYearEndMonth != command.Settings.FinancialYearEndMonth
            && await ledgerLocks.GetLockedThroughAsync(cancellationToken).ConfigureAwait(false) is not null)
        {
            return AppResponses.Failure<bool>(AppError.BusinessRule("The financial year cannot change once a year has been locked."));
        }

        settings.InterestTaxRate = command.Settings.InterestTaxRate;
        settings.DividendTaxRate = command.Settings.DividendTaxRate;
        settings.NonResidentInterestTaxRate = command.Settings.NonResidentInterestTaxRate;
        settings.NonResidentDividendTaxRate = command.Settings.NonResidentDividendTaxRate;
        settings.ReserveTransferRate = command.Settings.ReserveTransferRate;
        settings.MinimumCoreCapital = command.Settings.MinimumCoreCapital;
        settings.MinimumCoreToAssets = command.Settings.MinimumCoreToAssets;
        settings.MinimumCoreToDeposits = command.Settings.MinimumCoreToDeposits;
        settings.MinimumInstitutionalToAssets = command.Settings.MinimumInstitutionalToAssets;
        settings.MinimumInstitutionalToCore = command.Settings.MinimumInstitutionalToCore;
        settings.CapitalDeductions = command.Settings.CapitalDeductions;
        settings.FinancialYearEndMonth = command.Settings.FinancialYearEndMonth;

        if (saved is null)
        {
            await unitOfWork.BankingSettingsRepository.CreateAsync(settings, cancellationToken).ConfigureAwait(false);
        }
        else
        {
            await unitOfWork.BankingSettingsRepository.UpdateAsync(settings, cancellationToken).ConfigureAwait(false);
        }

        await unitOfWork.CompleteAsync(cancellationToken).ConfigureAwait(false);
        return AppResponses.Success("Settings saved.", true);
    }
}
