namespace ChronicleOfHeros.AccountManagement.Contracts;

/// <summary>An account's current administration settings and first-sign-in setup state.</summary>
/// <param name="Id">The identity-provider account identifier.</param>
/// <param name="Username">The username.</param>
/// <param name="Enabled">Whether the account can sign in.</param>
/// <param name="SetupPending">Whether Keycloak still requires first-sign-in actions.</param>
/// <param name="Player">Whether the Player role is assigned.</param>
/// <param name="Operator">Whether the Operator role is assigned.</param>
public sealed record UserSummary(string Id, string Username, bool Enabled, bool SetupPending, bool Player, bool Operator);
