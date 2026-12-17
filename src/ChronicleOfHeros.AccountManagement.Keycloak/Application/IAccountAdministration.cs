using ChronicleOfHeros.AccountManagement.Contracts;
using ChronicleOfHeros.AccountManagement.Keycloak.Domain;

namespace ChronicleOfHeros.AccountManagement.Keycloak.Application;

internal interface IAccountAdministration
{
    Task<CreateUserResult> CreateAsync(NewAccount account, CancellationToken cancellationToken);
    Task<UserListResult> ListAsync(CancellationToken cancellationToken);
    Task<UserManagementStatus> UpdateAsync(UpdateUserRequest request, CancellationToken cancellationToken);
    Task<UserManagementStatus> DeleteAsync(string userId, CancellationToken cancellationToken);
    Task<ResetPasswordResult> ResetPasswordAsync(string userId, CancellationToken cancellationToken);
}
