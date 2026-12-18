using FluentValidation;
using LS.Application.Features.ControlPlane.Modules.Commands;

namespace LS.Application.Features.ControlPlane.Modules.Validators;

internal sealed class SaveCatalogueEntryCommandValidator : AbstractValidator<SaveCatalogueEntryCommand>
{
    public SaveCatalogueEntryCommandValidator()
    {
        RuleFor(command => command.ModuleKey).NotEmpty().MaximumLength(80);
        RuleFor(command => command.Id).NotEmpty();
        RuleFor(command => command.Request).NotNull();

        When(command => command.Request is not null, () =>
        {
            RuleFor(command => command.Request.Title).NotEmpty().MaximumLength(120);
            RuleFor(command => command.Request.Description).NotNull().MaximumLength(300);
            RuleFor(command => command.Request.FeatureFlag).MaximumLength(120);
            RuleFor(command => command.Request.Icon).NotEmpty().MaximumLength(80).Matches("^[A-Za-z0-9_]+$").WithMessage("Choose an icon from the list.");
            RuleFor(command => command.Request.Placement).NotEmpty().MaximumLength(40);
            RuleFor(command => command.Request.DisplayOrder).InclusiveBetween(0, 10_000);
            RuleFor(command => command.Request.PermissionKeys).Must(keys => keys is null || keys.Count <= 200).WithMessage("Choose at most 200 permissions.");
            RuleFor(command => command.Request.OptionalPermissionKeys).Must(keys => keys is null || keys.Count <= 200).WithMessage("Choose at most 200 permissions.");
        });
    }
}
