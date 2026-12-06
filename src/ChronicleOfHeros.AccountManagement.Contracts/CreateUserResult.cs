namespace ChronicleOfHeros.AccountManagement.Contracts;

/// <summary>The outcome of creating an account.</summary>
public enum CreateUserStatus
{
    /// <summary>The account is ready for first sign-in.</summary>
    Created,
    /// <summary>The account details are invalid.</summary>
    InvalidInput,
    /// <summary>The username is already in use.</summary>
    UsernameExists,
    /// <summary>Provisioning failed; no credential is disclosed.</summary>
    ProvisioningFailed,
}

/// <summary>The result, including a temporary credential only after successful creation.</summary>
/// <param name="Status">The creation outcome.</param>
/// <param name="Username">The created account's username, when successful.</param>
/// <param name="TemporaryPassword">The one-time creation credential, when successful.</param>
public sealed record CreateUserResult(CreateUserStatus Status, string? Username = null, string? TemporaryPassword = null)
{
    /// <inheritdoc/>
    public override string ToString() => $"CreateUserResult {{ Status = {Status} }}";
}
