using LS.Application.Contracts.Interfaces.Common;
using LS.Application.Features.Membership.Contracts.Interfaces;
using LS.Domain.Features.Banking.Contracts;
using LS.Domain.Features.Banking.Savings;
using LS.Domain.Features.Banking.Savings.Entities;
using LS.Domain.Features.Banking.Savings.Enums;
using LS.Domain.Shared.Contracts.Common;
using LS.Domain.Shared.ValueObjects;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.Banking.Savings.Dtos;
using MediatR;

namespace LS.Application.Features.Banking.Savings.Commands;

/// <summary>Works out what every member of a product earned in a finished year. Nothing is paid until it is approved.</summary>
public sealed record PrepareSavingsInterestCommand(PrepareSavingsInterestRequest Request) : IRequest<AppResponse<Guid>>, INoCacheInvalidation;

internal sealed class PrepareSavingsInterestCommandHandler(
    IBankingUnitOfWork unitOfWork,
    ICurrentTenantProvider tenantProvider,
    ICurrentActorProvider actorProvider,
    IMemberDirectory members,
    TimeProvider timeProvider) : IRequestHandler<PrepareSavingsInterestCommand, AppResponse<Guid>>
{
    public async Task<AppResponse<Guid>> Handle(PrepareSavingsInterestCommand command, CancellationToken cancellationToken)
    {
        var request = command.Request;
        var tenantId = tenantProvider.TenantId;

        if (tenantId == Guid.Empty)
        {
            return AppResponses.Failure<Guid>(AppError.Forbidden("A tenant is required."));
        }

        var settings = await unitOfWork.BankingSettingsRepository.GetOrDefaultAsync(cancellationToken).ConfigureAwait(false);
        var year = new FinancialYear(request.Year, settings.FinancialYearEndMonth);
        var taxRate = request.WithholdingTaxRate ?? settings.InterestTaxRate;

        if (year.End >= SavingsInterestMath.KenyaDate(timeProvider.GetUtcNow()))
        {
            return AppResponses.Failure<Guid>(AppError.BusinessRule("Interest can be worked out only after the year has ended."));
        }

        if (!await unitOfWork.SavingsProductRepository
            .AnyAsync(p => p.TenantId == tenantId && p.Id == request.SavingsProductId, cancellationToken)
            .ConfigureAwait(false))
        {
            return AppResponses.NotFound<Guid>("Savings product not found.");
        }

        if (await unitOfWork.SavingsInterestRunRepository
            .AnyAsync(
                r => r.TenantId == tenantId && r.SavingsProductId == request.SavingsProductId && r.Year == request.Year
                    && r.Status != SavingsInterestRunStatus.Cancelled,
                cancellationToken)
            .ConfigureAwait(false))
        {
            return AppResponses.Conflict<Guid>($"Interest for {request.Year} already exists for this product.");
        }

        var movements = await unitOfWork.SavingsTransactionRepository
            .ListMovementsAsync(request.SavingsProductId, cancellationToken)
            .ConfigureAwait(false);

        var unreconciled = SavingsInterestMath.CountUnreconciled(movements);

        if (unreconciled > 0)
        {
            return AppResponses.Failure<Guid>(AppError.BusinessRule(
                $"{unreconciled} account(s) have a balance that differs from their transactions. Correct them before working out interest."));
        }

        var nonResidentTaxRate = request.WithholdingTaxRate ?? settings.NonResidentInterestTaxRate;
        var nonResidents = await members.GetNonResidentsAsync(tenantId, cancellationToken).ConfigureAwait(false);
        var due = SavingsInterestMath.ForYear(
            movements,
            year,
            request.Rate,
            memberId => nonResidents.Contains(memberId) ? nonResidentTaxRate : taxRate);

        if (due.Count == 0)
        {
            return AppResponses.Failure<Guid>(AppError.BusinessRule($"No member earned interest in {request.Year}."));
        }

        var actor = actorProvider.ActorId;
        var run = new SavingsInterestRun
        {
            TenantId = tenantId,
            SavingsProductId = request.SavingsProductId,
            Year = request.Year,
            Rate = request.Rate,
            WithholdingTaxRate = taxRate,
            Status = SavingsInterestRunStatus.Prepared,
            AccountCount = due.Count,
            TotalInterest = due.Sum(d => d.Interest),
            TotalTax = due.Sum(d => d.WithholdingTax),
            PreparedBy = actor,
            CreatedBy = actor
        };

        await unitOfWork.SavingsInterestRunRepository.CreateAsync(run, cancellationToken).ConfigureAwait(false);

        foreach (var item in due)
        {
            await unitOfWork.SavingsInterestAllocationRepository.CreateAsync(
                new SavingsInterestAllocation
                {
                    TenantId = tenantId,
                    SavingsInterestRunId = run.Id,
                    SavingsAccountId = item.AccountId,
                    MemberId = item.MemberId,
                    AverageBalance = item.AverageBalance,
                    Interest = item.Interest,
                    WithholdingTax = item.WithholdingTax,
                    CreatedBy = actor
                },
                cancellationToken)
                .ConfigureAwait(false);
        }

        await unitOfWork.CompleteAsync(cancellationToken).ConfigureAwait(false);
        return AppResponses.Success("Interest prepared for approval.", run.Id);
    }
}
