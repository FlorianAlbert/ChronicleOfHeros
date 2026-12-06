# Solution: capabilities

Scope: which capabilities exist, what each owns, and how hosts install and consume them.
Load when: adding a capability, moving behavior between capabilities or hosts, or wiring a capability into a host.
Parent: [ARCHITECTURE.md](../../../ARCHITECTURE.md) · Neighbours: [projects.md](projects.md)

Account management is implemented by `ChronicleOfHeros.AccountManagement.Contracts`
and `ChronicleOfHeros.AccountManagement.Keycloak`. It exposes `IUserRegistration.CreateAsync`
for Operator-mediated account creation, with independent Player/Operator roles
and a temporary credential returned only after provisioning succeeds.

Web installs the capability through `AddAccountManagement(options => options.EnableKeycloakAdministration())`
and invokes its contract from the InteractiveServer creation form. The API exposes no
application operations and does not install this capability. Keycloak owns
identity persistence; no application database or migrations are introduced.

See [account-management components](../capabilities/account-management/components.md)
and [ADR 0006](../../adr/0006-identity-backed-jwt-authentication.md).
