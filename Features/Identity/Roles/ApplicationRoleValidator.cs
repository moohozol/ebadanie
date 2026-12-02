using FluentValidation;
using Microsoft.Extensions.Localization;
using Ebadanie.Models;

namespace Ebadanie.Features.Identity.Roles;

public sealed class ApplicationRoleValidator : AbstractValidator<ApplicationRole>
{
    public ApplicationRoleValidator(IStringLocalizer<LocalizationResource> localizer)
    {
        RuleFor(role => role.Name)
            .NotEmpty()
            .WithMessage(localizer["NameRequired"]);
    }
}