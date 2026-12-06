using ChronicleOfHeros.AccountManagement.Contracts;
using ChronicleOfHeros.AccountManagement.Keycloak.Domain;

namespace ChronicleOfHeros.AccountManagement.Keycloak.Application;

internal sealed class UserRegistration(IAccountProvisioner provisioner) : IUserRegistration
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
            ? provisioner.CreateAsync(account, cancellationToken)
            : Task.FromResult(new CreateUserResult(CreateUserStatus.InvalidInput));
    }

    private static string? NormalizeName(string? name) => string.IsNullOrWhiteSpace(name) ? null : name.Trim();
}
