using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Mvc;

namespace ChronicleOfHeros.Web.Endpoints;

internal sealed class LoginEndpoint
{
    internal static void Map(IEndpointRouteBuilder endpoints)
    {
        _ = endpoints.MapPost(
                "/authentication/login",
                (LoginEndpoint endpoint, [FromForm] string? returnUrl) => endpoint.Handle(returnUrl))
            .WithMetadata(new RequireAntiforgeryTokenAttribute());
    }

#pragma warning disable CA1822 // Instance handler keeps the adapter resolved through dependency injection.
    private IResult Handle(string? returnUrl) =>
#pragma warning restore CA1822
        Results.Challenge(
            new AuthenticationProperties { RedirectUri = LocalReturnPath.GetSafe(returnUrl) },
            [OpenIdConnectDefaults.AuthenticationScheme]);
}
