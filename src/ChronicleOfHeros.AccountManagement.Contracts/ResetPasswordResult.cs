namespace ChronicleOfHeros.AccountManagement.Contracts;

/// <summary>The result, including a temporary credential only after a successful password reset.</summary>
/// <param name="Status">The reset outcome; failure may mean the password changed without a confirmed response.</param>
/// <param name="Username">The account's username, when successful.</param>
/// <param name="TemporaryPassword">The one-time reset credential, when successful.</param>
public sealed record ResetPasswordResult(UserManagementStatus Status, string? Username = null, string? TemporaryPassword = null)
{
    /// <inheritdoc/>
    public override string ToString() => $"ResetPasswordResult {{ Status = {Status} }}";
}
