using FluentValidation;
using Microsoft.Extensions.Localization;
using RadzenBlazorTemplate.Models;

namespace RadzenBlazorTemplate.Features.Identity.Roles;

public sealed class ApplicationRoleValidator : AbstractValidator<ApplicationRole>
{
    public ApplicationRoleValidator(IStringLocalizer<LocalizationResource> localizer)
    {
        RuleFor(role => role.Name)
            .NotEmpty()
            .WithMessage(localizer["NameRequired"]);
    }
}