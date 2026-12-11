namespace ChronicleOfHeros.Api.Extensions;

internal static class AuthenticationExtensions
{
    extension(WebApplicationBuilder builder)
    {
        public WebApplicationBuilder AddKeycloakAuthentication()
        {
            _ = builder.Services.AddAuthentication()
                .AddKeycloakJwtBearer(
                    serviceName: "keycloak",
                    realm: "chronicleofheroes",
                    options =>
                    {
                        // The default "https+http://" authority fails the HTTPS metadata check; resolve HTTPS only.
                        options.Authority = "https://keycloak/realms/chronicleofheroes";
                        options.Audience = "chronicleofheroes-api";
                    });
            _ = builder.Services.AddAuthorizationBuilder();

            return builder;
        }
    }
}
