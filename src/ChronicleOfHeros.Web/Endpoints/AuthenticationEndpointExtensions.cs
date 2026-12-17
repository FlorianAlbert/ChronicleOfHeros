namespace ChronicleOfHeros.Web.Endpoints;

internal static class AuthenticationEndpointExtensions
{
    extension(WebApplicationBuilder builder)
    {
        public WebApplicationBuilder AddAuthenticationEndpoints()
        {
            _ = builder.Services.AddScoped(_ => new LoginEndpoint());
            _ = builder.Services.AddScoped(_ => new LogoutEndpoint());
            _ = builder.Services.AddScoped(_ => new ProfileActionEndpoint());

            return builder;
        }
    }

    extension(WebApplication webApplication)
    {
        public WebApplication MapAuthenticationEndpoints()
        {
            LoginEndpoint.Map(webApplication);
            LogoutEndpoint.Map(webApplication);
            ProfileActionEndpoint.Map(webApplication);
            return webApplication;
        }
    }
}
