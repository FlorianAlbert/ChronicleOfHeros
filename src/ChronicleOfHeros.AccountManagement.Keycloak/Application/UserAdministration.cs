using ChronicleOfHeros.AccountManagement.Contracts;
using ChronicleOfHeros.AccountManagement.Keycloak.Domain;

namespace ChronicleOfHeros.AccountManagement.Keycloak.Application;

internal sealed class UserAdministration(IAccountAdministration administration) : IUserAdministration
{
    public Task<CreateUserResult> CreateAsync(CreateUserRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        NewAccount account = new(
            request.Username?.Trim() ?? string.Empty,
            NormalizeName(request.FirstName),
            NormalizeName(request.LastName),
            request.Player,
            request.Operator);
        return account.IsValid
            ? administration.CreateAsync(account, cancellationToken)
            : Task.FromResult(new CreateUserResult(CreateUserStatus.InvalidInput));
    }

    public Task<UserListResult> ListAsync(CancellationToken cancellationToken = default)
        => administration.ListAsync(cancellationToken);

    public Task<UserManagementStatus> UpdateAsync(string operatorId, UpdateUserRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(operatorId);
        ArgumentNullException.ThrowIfNull(request);
        ArgumentException.ThrowIfNullOrWhiteSpace(request.UserId);
        return operatorId == request.UserId && (!request.Enabled || !request.Operator)
            ? Task.FromResult(UserManagementStatus.SelfProtected)
            : administration.UpdateAsync(request, cancellationToken);
    }

    public Task<UserManagementStatus> DeleteAsync(string operatorId, string userId, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(operatorId);
        ArgumentException.ThrowIfNullOrWhiteSpace(userId);
        return operatorId == userId
            ? Task.FromResult(UserManagementStatus.SelfProtected)
            : administration.DeleteAsync(userId, cancellationToken);
    }

    public Task<ResetPasswordResult> ResetPasswordAsync(string operatorId, string userId, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(operatorId);
        ArgumentException.ThrowIfNullOrWhiteSpace(userId);
        return operatorId == userId
            ? Task.FromResult(new ResetPasswordResult(UserManagementStatus.SelfProtected))
            : administration.ResetPasswordAsync(userId, cancellationToken);
    }

    private static string? NormalizeName(string? name) => string.IsNullOrWhiteSpace(name) ? null : name.Trim();
}
