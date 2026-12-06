namespace ChronicleOfHeros.AccountManagement.Keycloak.DependencyInjection;

/// <summary>Selects the account-management provider.</summary>
public sealed class AccountManagementOptions
{
    internal bool KeycloakAdministrationEnabled { get; private set; }

    /// <summary>Enables Keycloak account administration using server-side configuration.</summary>
    public void EnableKeycloakAdministration() => KeycloakAdministrationEnabled = true;
}
