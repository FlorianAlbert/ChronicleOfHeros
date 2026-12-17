namespace ChronicleOfHeros.AccountManagement.Contracts;

/// <summary>Creates, lists, and administers accounts for Operators.</summary>
public interface IUserAdministration
{
    /// <summary>Creates an account and returns its temporary credential only on success.</summary>
    /// <param name="request">The account details and independent role selections.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The creation outcome.</returns>
    Task<CreateUserResult> CreateAsync(CreateUserRequest request, CancellationToken cancellationToken = default);

    /// <summary>Lists all user accounts.</summary>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The list or an explicit failure.</returns>
    Task<UserListResult> ListAsync(CancellationToken cancellationToken = default);

    /// <summary>Updates roles and enabled status without allowing an Operator to lock themselves out.</summary>
    /// <param name="operatorId">The authenticated Operator's identity-provider subject.</param>
    /// <param name="request">The account identifier and desired settings.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The update outcome.</returns>
    Task<UserManagementStatus> UpdateAsync(string operatorId, UpdateUserRequest request, CancellationToken cancellationToken = default);

    /// <summary>Deletes an account other than the authenticated Operator's own account.</summary>
    /// <param name="operatorId">The authenticated Operator's identity-provider subject.</param>
    /// <param name="userId">The account identifier.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The deletion outcome.</returns>
    Task<UserManagementStatus> DeleteAsync(string operatorId, string userId, CancellationToken cancellationToken = default);

    /// <summary>Resets another account's password to a temporary credential that must be replaced at next sign-in.</summary>
    /// <param name="operatorId">The authenticated Operator's identity-provider subject.</param>
    /// <param name="userId">The account identifier.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The reset outcome, with a temporary credential only on success.</returns>
    Task<ResetPasswordResult> ResetPasswordAsync(string operatorId, string userId, CancellationToken cancellationToken = default);
}
