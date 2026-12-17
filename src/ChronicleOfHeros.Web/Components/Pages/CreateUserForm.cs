using System.ComponentModel.DataAnnotations;

using Microsoft.Extensions.Localization;

namespace ChronicleOfHeros.Web.Components.Pages;

internal sealed class CreateUserForm : IValidatableObject
{
    public string Username { get; set; } = string.Empty;
    public string? FirstName { get; set; }
    public string? LastName { get; set; }
    public bool Player { get; set; }
    public bool Operator { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        IStringLocalizer<CreateUser> localizer = validationContext.GetRequiredService<IStringLocalizer<CreateUser>>();
        if (string.IsNullOrWhiteSpace(Username) || Username.Trim().Length is < 3 or > 255
            || Username.Trim().Any(character => char.IsWhiteSpace(character) || char.IsControl(character)))
        {
            yield return new(localizer["InvalidInput"], [nameof(Username)]);
        }

        if (FirstName?.Trim().Length > 255 || LastName?.Trim().Length > 255)
        {
            yield return new(localizer["InvalidInput"], [nameof(FirstName), nameof(LastName)]);
        }
    }
}
