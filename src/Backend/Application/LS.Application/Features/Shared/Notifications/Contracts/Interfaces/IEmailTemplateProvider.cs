using LS.Domain.Features.Shared.EmailTemplates.Entities;
using LS.SharedKernel.Features.Shared.EmailTemplates.Enums;

namespace LS.Application.Features.Shared.Notifications.Contracts.Interfaces;

/// <summary>Shared-owned lookup of the tenant's email template, used by composers in every context.</summary>
public interface IEmailTemplateProvider
{
    Task<EmailTemplate?> FindAsync(EmailTemplateType emailTemplateType, CancellationToken cancellationToken);
}
