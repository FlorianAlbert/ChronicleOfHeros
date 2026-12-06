namespace ChronicleOfHeros.AccountManagement.Contracts;

/// <summary>Details for a new account. Names are optional; roles are independent.</summary>
/// <param name="Username">The unique login name.</param>
/// <param name="FirstName">The optional first name.</param>
/// <param name="LastName">The optional last name.</param>
/// <param name="Player">Whether to assign Player.</param>
/// <param name="Operator">Whether to assign Operator.</param>
public sealed record CreateUserRequest(string Username, string? FirstName, string? LastName, bool Player, bool Operator);
