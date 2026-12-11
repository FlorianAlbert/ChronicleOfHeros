namespace ChronicleOfHeros.AccountManagement.Contracts;

/// <summary>The account list or an explicit provider failure.</summary>
/// <param name="Status">The listing outcome.</param>
/// <param name="Users">The complete list on success, otherwise null.</param>
public sealed record UserListResult(UserManagementStatus Status, IReadOnlyList<UserSummary>? Users = null);
