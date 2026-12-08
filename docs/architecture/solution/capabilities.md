# Solution: capabilities

Scope: which capabilities exist, what each owns, and how hosts install and consume them.
Load when: adding a capability, moving behavior between capabilities or hosts, or wiring a capability into a host.
Parent: [ARCHITECTURE.md](../../../ARCHITECTURE.md) · Neighbours: [projects.md](projects.md)

Account management is implemented by `ChronicleOfHeros.AccountManagement.Contracts`
and `ChronicleOfHeros.AccountManagement.Keycloak`. It exposes one `IUserAdministration`
contract. `CreateAsync` performs Operator-mediated account creation, with independent Player/Operator roles
and a temporary credential returned only after provisioning succeeds.
`ListAsync`, `UpdateAsync`, and `DeleteAsync` administer
existing accounts, with enforced protection against an Operator disabling/deleting
themselves or removing their own Operator role.

Web installs the capability through `AddAccountManagement(options => options.EnableKeycloakAdministration())`
and invokes its contracts from the Operator-only InteractiveServer user list and
creation form. The list is the account-management navigation entry point. The API exposes no
application operations and does not install this capability. Keycloak owns
identity persistence; no application database or migrations are introduced.

See [account-management components](../capabilities/account-management/components.md)
and [ADR 0006](../../adr/0006-identity-backed-jwt-authentication.md).
