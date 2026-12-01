using LS.Application.Features.Shared.Notifications.Contracts.Interfaces;
using LS.Domain.Features.Shared.Contracts;
using LS.Domain.Features.Shared.EmailTemplates.Entities;
using LS.SharedKernel.Extensions;
using LS.SharedKernel.Features.Shared.EmailTemplates.Enums;

namespace LS.Infrastructure.Features.Shared.Notifications.Contracts.Implementations.Services;

internal sealed class EmailTemplateProvider(ISharedUnitOfWork unitOfWork) : IEmailTemplateProvider
{
    public Task<EmailTemplate?> FindAsync(EmailTemplateType emailTemplateType, CancellationToken cancellationToken)
    {
        var name = emailTemplateType.ToDisplayString();
        return unitOfWork.EmailTemplateRepository.FirstOrDefaultAsync(template => template.Name == name, cancellationToken);
    }
}
