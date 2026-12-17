using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Mvc;

namespace ChronicleOfHeros.Web.Endpoints;

internal sealed class ProfileActionEndpoint
{
    internal const string KeycloakActionProperty = "keycloak-action";

    internal static void Map(IEndpointRouteBuilder endpoints)
    {
        _ = endpoints.MapPost(
                "/profile/actions",
                (ProfileActionEndpoint endpoint, [FromForm] string action) => endpoint.Handle(action))
            .WithMetadata(new RequireAntiforgeryTokenAttribute())
            .RequireAuthorization();
    }

#pragma warning disable CA1822 // Instance handler keeps the adapter resolved through dependency injection.
    private IResult Handle(string action)
#pragma warning restore CA1822
    {
        string? keycloakAction = action switch
        {
            "edit" => "UPDATE_PROFILE",
            "change-password" => "UPDATE_PASSWORD",
            _ => null,
        };
        if (keycloakAction is null)
        {
            return Results.NotFound();
        }

        AuthenticationProperties properties = new() { RedirectUri = "/profile" };
        properties.Items[KeycloakActionProperty] = keycloakAction;
        return Results.Challenge(properties, [OpenIdConnectDefaults.AuthenticationScheme]);
    }
}
