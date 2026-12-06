using LS.Domain.Features.Accounting.Contracts;
using LS.Domain.Features.Accounting.Entities;
using LS.Domain.Shared.Contracts.Common;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.Accounting.Dtos;
using MediatR;
using LS.Application.Contracts.Interfaces.Common;

namespace LS.Application.Features.Accounting.Commands;

public sealed record UpsertLedgerAccountMappingCommand(UpsertLedgerAccountMappingRequest Request)
    : IRequest<AppResponse<Guid>>, INoCacheInvalidation;

internal sealed class UpsertLedgerAccountMappingCommandHandler(
    IAccountingUnitOfWork unitOfWork,
    ICurrentTenantProvider tenantProvider,
    ICurrentActorProvider actorProvider)
    : IRequestHandler<UpsertLedgerAccountMappingCommand, AppResponse<Guid>>
{
    public async Task<AppResponse<Guid>> Handle(UpsertLedgerAccountMappingCommand command, CancellationToken cancellationToken)
    {
        var request = command.Request;
        var tenantId = tenantProvider.TenantId;
        var subjectId = LedgerAccountSubjects.IsTenantWide(request.Subject) ? Guid.Empty : request.SubjectId!.Value;

        var accountIds = new[] { (Guid?)request.ControlGlAccountId, request.InterestGlAccountId }
            .Where(id => id.HasValue)
            .Select(id => id!.Value)
            .Distinct()
            .ToArray();
        var accounts = await unitOfWork.AccountRepository
            .ListAsync(q => q.Where(a => a.TenantId == tenantId && accountIds.Contains(a.Id)), cancellationToken)
            .ConfigureAwait(false);

        var rejection = ValidateAccounts(request, accounts);
        if (rejection is not null)
        {
            return AppResponses.Failure<Guid>(rejection);
        }

        var mapping = await unitOfWork.LedgerAccountMappingRepository
            .FirstOrDefaultAsync(m => m.TenantId == tenantId && m.Subject == request.Subject && m.SubjectId == subjectId, cancellationToken)
            .ConfigureAwait(false);
        var actorId = actorProvider.ActorId;

        if (mapping is null)
        {
            mapping = new LedgerAccountMapping
            {
                TenantId = tenantId,
                Subject = request.Subject,
                SubjectId = subjectId,
                CreatedBy = actorId
            };
            Apply(mapping, request);
            await unitOfWork.LedgerAccountMappingRepository.CreateAsync(mapping, cancellationToken).ConfigureAwait(false);
        }
        else
        {
            Apply(mapping, request);
            mapping.UpdatedAt = DateTimeOffset.UtcNow;
            mapping.UpdatedBy = actorId;
            await unitOfWork.LedgerAccountMappingRepository.UpdateAsync(mapping, cancellationToken).ConfigureAwait(false);
        }

        await unitOfWork.CompleteAsync(cancellationToken).ConfigureAwait(false);
        return AppResponses.Success("Ledger account mapping saved.", mapping.Id);
    }

    private static AppError? ValidateAccounts(UpsertLedgerAccountMappingRequest request, IReadOnlyCollection<Account> accounts)
    {
        var control = accounts.FirstOrDefault(a => a.Id == request.ControlGlAccountId);
        if (control is null)
        {
            return AppError.NotFound("Control ledger account was not found.");
        }

        if (!control.IsActive)
        {
            return AppError.BusinessRule("Control ledger account is inactive.");
        }

        var expectedControl = LedgerAccountSubjects.ControlAccountType(request.Subject);
        if (control.AccountType != expectedControl)
        {
            return AppError.BusinessRule($"Control ledger account must be a {expectedControl} account for {request.Subject}.");
        }

        if (!request.InterestGlAccountId.HasValue)
        {
            return null;
        }

        var interest = accounts.FirstOrDefault(a => a.Id == request.InterestGlAccountId.Value);
        if (interest is null)
        {
            return AppError.NotFound("Interest ledger account was not found.");
        }

        if (!interest.IsActive)
        {
            return AppError.BusinessRule("Interest ledger account is inactive.");
        }

        var expectedInterest = LedgerAccountSubjects.InterestAccountType(request.Subject);
        return interest.AccountType == expectedInterest
            ? null
            : AppError.BusinessRule($"Interest ledger account must be a {expectedInterest} account for {request.Subject}.");
    }

    private static void Apply(LedgerAccountMapping mapping, UpsertLedgerAccountMappingRequest request)
    {
        mapping.ControlGlAccountId = request.ControlGlAccountId;
        mapping.InterestGlAccountId = request.InterestGlAccountId;
        mapping.Description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim();
    }
}
