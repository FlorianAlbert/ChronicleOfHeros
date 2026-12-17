using System.Globalization;

using ChronicleOfHeros.Web.Endpoints;

using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;

namespace ChronicleOfHeros.Web.Extensions;

internal static class AuthenticationExtensions
{
    extension(WebApplicationBuilder builder)
    {
        public WebApplicationBuilder AddKeycloakAuthentication()
        {
            _ = builder.Services.AddAuthentication(options =>
                {
                    options.DefaultScheme = CookieAuthenticationDefaults.AuthenticationScheme;
                    options.DefaultChallengeScheme = OpenIdConnectDefaults.AuthenticationScheme;
                })
                .AddCookie(options => options.AccessDeniedPath = "/access-denied")
                .AddKeycloakOpenIdConnect(
                    serviceName: "keycloak",
                    realm: "chronicleofheroes",
                    options =>
                    {
                        // The default "https+http://" authority fails the HTTPS metadata check; resolve HTTPS only.
                        options.Authority = "https://keycloak/realms/chronicleofheroes";
                        options.ClientId = "chronicleofheroes-web";
                        options.ResponseType = OpenIdConnectResponseType.Code;
                        // Keeps the id_token for the Keycloak end-session request on sign-out.
                        options.SaveTokens = true;
                        options.MapInboundClaims = false;
                        options.TokenValidationParameters.NameClaimType = "preferred_username";
                        options.TokenValidationParameters.RoleClaimType = "application_roles";
                        options.Events.OnRedirectToIdentityProvider = context =>
                        {
                            context.ProtocolMessage.SetParameter("ui_locales", CultureInfo.CurrentUICulture.TwoLetterISOLanguageName);
                            if (context.Properties.Items.TryGetValue(ProfileActionEndpoint.KeycloakActionProperty, out string? action)
                                && action is not null)
                            {
                                context.ProtocolMessage.SetParameter("kc_action", action);
                                if (action == "UPDATE_PASSWORD")
                                {
                                    context.ProtocolMessage.Prompt = "login";
                                }
                            }

                            return Task.CompletedTask;
                        };
                    });
            _ = builder.Services.AddAuthorizationBuilder()
                .AddPolicy("Operator", policy => policy.RequireRole("Operator"));
            _ = builder.Services.AddCascadingAuthenticationState();

            return builder;
        }
    }
}
