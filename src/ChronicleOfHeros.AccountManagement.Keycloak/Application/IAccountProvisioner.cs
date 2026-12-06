using ChronicleOfHeros.AccountManagement.Contracts;
using ChronicleOfHeros.AccountManagement.Keycloak.Domain;

namespace ChronicleOfHeros.AccountManagement.Keycloak.Application;

internal interface IAccountProvisioner
{
    Task<CreateUserResult> CreateAsync(NewAccount account, CancellationToken cancellationToken);
}
