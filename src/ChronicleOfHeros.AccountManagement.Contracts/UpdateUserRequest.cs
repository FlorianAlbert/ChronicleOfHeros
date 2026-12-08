namespace ChronicleOfHeros.AccountManagement.Contracts;

/// <summary>The desired independent roles and enabled status of an account.</summary>
/// <param name="UserId">The identity-provider account identifier.</param>
/// <param name="Player">Whether to assign Player.</param>
/// <param name="Operator">Whether to assign Operator.</param>
/// <param name="Enabled">Whether to enable sign-in.</param>
public sealed record UpdateUserRequest(string UserId, bool Player, bool Operator, bool Enabled);
