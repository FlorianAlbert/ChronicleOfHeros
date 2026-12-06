using ChronicleOfHeros.AccountManagement.Contracts;
using ChronicleOfHeros.AccountManagement.Keycloak.Application;
using ChronicleOfHeros.AccountManagement.Keycloak.Infrastructure;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace ChronicleOfHeros.AccountManagement.Keycloak.DependencyInjection;

/// <summary>Installs the account-management capability.</summary>
public static class AccountManagementExtensions
{
    extension(IHostApplicationBuilder builder)
    {
        /// <summary>Registers account creation with startup-validated administration configuration.</summary>
        /// <param name="configure">Selects the provider.</param>
        /// <returns>The host builder.</returns>
        public IHostApplicationBuilder AddAccountManagement(Action<AccountManagementOptions> configure)
        {
            ArgumentNullException.ThrowIfNull(builder);
            ArgumentNullException.ThrowIfNull(configure);
            AccountManagementOptions options = new();
            configure(options);
            if (!options.KeycloakAdministrationEnabled)
            {
                throw new InvalidOperationException("Select a provider with EnableKeycloakAdministration().");
            }

            string secret = builder.Configuration["KeycloakAdministration:ClientSecret"]
                ?? throw new InvalidOperationException("KeycloakAdministration:ClientSecret is required.");
            if (string.IsNullOrWhiteSpace(secret))
            {
                throw new InvalidOperationException("KeycloakAdministration:ClientSecret is required.");
            }

            _ = builder.Services.AddSingleton(new KeycloakAdministrationOptions { ClientSecret = secret });
#pragma warning disable EXTEXP0001 // Account provisioning must never inherit retries of mutating requests.
            _ = builder.Services.AddHttpClient("KeycloakAccountManagement",
                client => client.BaseAddress = new Uri("https://keycloak"))
                .RemoveAllResilienceHandlers();
#pragma warning restore EXTEXP0001
            _ = builder.Services.AddScoped<IAccountProvisioner>(services => new KeycloakAccountProvisioner(
                services.GetRequiredService<IHttpClientFactory>().CreateClient("KeycloakAccountManagement"),
                services.GetRequiredService<KeycloakAdministrationOptions>(),
                services.GetRequiredService<ILogger<KeycloakAccountProvisioner>>()));
            _ = builder.Services.AddScoped<IUserRegistration>(services =>
                new UserRegistration(services.GetRequiredService<IAccountProvisioner>()));
            return builder;
        }
    }
}
