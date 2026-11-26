using FluentValidation;
using Microsoft.Extensions.Localization;
using RadzenBlazorTemplate.Models;

namespace RadzenBlazorTemplate.Features.Identity.Users;

public sealed class ApplicationUserValidator : AbstractValidator<ApplicationUser>
{
    public ApplicationUserValidator(IStringLocalizer<LocalizationResource> localizer)
    {
        RuleFor(user => user.Email)
            .NotEmpty()
            .WithMessage(localizer["EmailRequired"])
            .EmailAddress()
            .WithMessage(localizer["InvalidEmail"]);

        RuleFor(user => user.ConfirmPassword)
            .NotEmpty()
            .When(user => !string.IsNullOrWhiteSpace(user.Password))
            .WithMessage(localizer["ConfirmPasswordRequired"]);

        RuleFor(user => user.ConfirmPassword)
            .Equal(user => user.Password)
            .When(user => !string.IsNullOrWhiteSpace(user.Password) && !string.IsNullOrWhiteSpace(user.ConfirmPassword))
            .WithMessage(localizer["PasswordsMustMatch"]);
    }
}