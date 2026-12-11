using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;

namespace ChronicleOfHeros.Web.Endpoints;

internal sealed class LogoutEndpoint
{
    // Without bound form values, the metadata is what enforces the CSRF check.
    internal static void Map(IEndpointRouteBuilder endpoints)
    {
        _ = endpoints.MapPost(
                "/authentication/logout",
                (LogoutEndpoint endpoint) => endpoint.Handle())
            .WithMetadata(new RequireAntiforgeryTokenAttribute());
    }

#pragma warning disable CA1822 // Instance handler keeps the adapter resolved through dependency injection.
    private IResult Handle() =>
#pragma warning restore CA1822
        Results.SignOut(
            new AuthenticationProperties { RedirectUri = "/" },
            [CookieAuthenticationDefaults.AuthenticationScheme, OpenIdConnectDefaults.AuthenticationScheme]);
}
