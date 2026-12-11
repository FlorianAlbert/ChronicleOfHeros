namespace ChronicleOfHeros.Web.Endpoints;

internal static class AuthenticationEndpointExtensions
{
    extension(WebApplicationBuilder builder)
    {
        public WebApplicationBuilder AddAuthenticationEndpoints()
        {
            _ = builder.Services.AddScoped(_ => new LoginEndpoint());
            _ = builder.Services.AddScoped(_ => new LogoutEndpoint());

            return builder;
        }
    }

    extension(WebApplication webApplication)
    {
        public WebApplication MapAuthenticationEndpoints()
        {
            LoginEndpoint.Map(webApplication);
            LogoutEndpoint.Map(webApplication);
            return webApplication;
        }
    }
}
