using LS.Application.Contracts.Interfaces.Common;
using LS.Application.Features.Membership.Contracts.Interfaces;
using LS.Domain.Features.Banking.Contracts;
using LS.Domain.Features.Banking.Dividends;
using LS.Domain.Features.Banking.Dividends.Entities;
using LS.Domain.Features.Banking.Dividends.Enums;
using LS.Domain.Shared.Contracts.Common;
using LS.Domain.Shared.ValueObjects;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.Banking.Dividends.Dtos;
using MediatR;

namespace LS.Application.Features.Banking.Dividends.Commands;

/// <summary>Works out what every member earned on their shares in a finished year. Nothing is owed until it is approved.</summary>
public sealed record PrepareDividendCommand(PrepareDividendRequest Request) : IRequest<AppResponse<Guid>>, INoCacheInvalidation;

internal sealed class PrepareDividendCommandHandler(
    IBankingUnitOfWork unitOfWork,
    ICurrentTenantProvider tenantProvider,
    ICurrentActorProvider actorProvider,
    DividendRules dividendRules,
    IMemberDirectory members,
    TimeProvider timeProvider) : IRequestHandler<PrepareDividendCommand, AppResponse<Guid>>
{
    public async Task<AppResponse<Guid>> Handle(PrepareDividendCommand command, CancellationToken cancellationToken)
    {
        var request = command.Request;
        var tenantId = tenantProvider.TenantId;

        if (tenantId == Guid.Empty)
        {
            return AppResponses.Failure<Guid>(AppError.Forbidden("A tenant is required."));
        }

        var settings = await unitOfWork.BankingSettingsRepository.GetOrDefaultAsync(cancellationToken).ConfigureAwait(false);
        var year = new FinancialYear(request.Year, settings.FinancialYearEndMonth);

        if (year.End >= KenyaTime.DateOf(timeProvider.GetUtcNow()))
        {
            return AppResponses.Failure<Guid>(AppError.BusinessRule("A dividend can be worked out only after the year has ended."));
        }

        if (!await unitOfWork.SavingsProductRepository
            .AnyAsync(p => p.TenantId == tenantId && p.Id == request.SavingsProductId && p.IsActive, cancellationToken)
            .ConfigureAwait(false))
        {
            return AppResponses.NotFound<Guid>("Savings product not found.");
        }

        if (await unitOfWork.DividendRunRepository
            .AnyAsync(
                r => r.TenantId == tenantId && r.Year == request.Year && r.Status != DividendRunStatus.Cancelled,
                cancellationToken)
            .ConfigureAwait(false))
        {
            return AppResponses.Conflict<Guid>($"A dividend for {request.Year} already exists.");
        }

        var movements = await unitOfWork.ShareTransactionRepository.ListMovementsAsync(cancellationToken).ConfigureAwait(false);
        var unreconciled = DividendMath.CountUnreconciled(movements);

        if (unreconciled > 0)
        {
            return AppResponses.Failure<Guid>(AppError.BusinessRule(
                $"{unreconciled} share account(s) have a value that differs from their transactions. Correct them before working out a dividend."));
        }

        var nonResidents = await members.GetNonResidentsAsync(tenantId, cancellationToken).ConfigureAwait(false);
        var due = DividendMath.ForYear(
            movements,
            year,
            request.Rate,
            memberId => nonResidents.Contains(memberId) ? settings.NonResidentDividendTaxRate : settings.DividendTaxRate);

        if (due.Count == 0)
        {
            return AppResponses.Failure<Guid>(AppError.BusinessRule($"No member earned a dividend in {request.Year}."));
        }

        var total = due.Sum(d => d.Dividend);

        var requirements = await dividendRules.GetAsync(year, settings, total, cancellationToken).ConfigureAwait(false);

        if (requirements.CheckSurplus(total) is { } problem)
        {
            return AppResponses.Failure<Guid>(problem);
        }

        var actor = actorProvider.ActorId;
        var run = new DividendRun
        {
            TenantId = tenantId,
            Year = request.Year,
            Rate = request.Rate,
            WithholdingTaxRate = settings.DividendTaxRate,
            SavingsProductId = request.SavingsProductId,
            Status = DividendRunStatus.Prepared,
            MemberCount = due.Count,
            TotalDividend = total,
            TotalTax = due.Sum(d => d.WithholdingTax),
            PreparedBy = actor,
            CreatedBy = actor
        };

        await unitOfWork.DividendRunRepository.CreateAsync(run, cancellationToken).ConfigureAwait(false);

        foreach (var item in due)
        {
            await unitOfWork.DividendAllocationRepository.CreateAsync(
                new DividendAllocation
                {
                    TenantId = tenantId,
                    DividendRunId = run.Id,
                    MemberId = item.MemberId,
                    AverageShares = item.AverageShares,
                    Dividend = item.Dividend,
                    WithholdingTax = item.WithholdingTax,
                    CreatedBy = actor
                },
                cancellationToken)
                .ConfigureAwait(false);
        }

        await unitOfWork.CompleteAsync(cancellationToken).ConfigureAwait(false);
        return AppResponses.Success("Dividend prepared for approval.", run.Id);
    }
}
