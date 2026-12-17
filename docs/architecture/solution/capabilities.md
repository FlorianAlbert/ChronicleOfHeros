# Solution: capabilities

Scope: which capabilities exist, what each owns, and how hosts install and consume them.
Load when: adding a capability, moving behavior between capabilities or hosts, or wiring a capability into a host.
Parent: [ARCHITECTURE.md](../../../ARCHITECTURE.md) · Neighbours: [projects.md](projects.md)

Account management is implemented by `ChronicleOfHeros.AccountManagement.Contracts`
and `ChronicleOfHeros.AccountManagement.Keycloak`. It exposes one `IUserAdministration`
contract. `CreateAsync` performs Operator-mediated account creation, with independent Player/Operator roles
and a temporary credential returned only after provisioning succeeds.
`ListAsync`, `UpdateAsync`, `DeleteAsync`, and `ResetPasswordAsync` administer
existing accounts. Operators cannot disable or delete their own account, remove
their own Operator role, or reset their own password. Password resets return a
generated temporary credential only on success and require replacement at next sign-in.

Web installs the capability through `AddKeycloakAccountManagement()`
and invokes its contracts from the Operator-only InteractiveServer user list and
creation form. The list is the account-management navigation entry point. The API exposes no
application operations and does not install this capability. Keycloak owns
identity persistence; no application database or migrations are introduced.

See [account-management components](../capabilities/account-management/components.md)
and [ADR 0006](../../adr/0006-identity-backed-jwt-authentication.md).

## Enforced rules

`tests/ChronicleOfHeros.Architecture.Tests` enforces the capability rules of
[ADR 0007](../../adr/0007-contract-first-capability-architecture.md) for every
capability, identified by a `ChronicleOfHeros.<Name>.Contracts` project:

| Rule | Test class |
|---|---|
| Reference direction: exactly one implementation project per capability; only executable hosts and `<Implementation>.Tests` reference it | `CapabilityRulesTests` |
| Internal layers: every implementation type is in `Domain`, `Application`, `Infrastructure`, or `DependencyInjection`. `Domain` depends only on itself and `System.*`. `Application` depends only on `Domain`, the contracts, its own ports, and `System.*`. `Infrastructure` implements every `Application` port. Only `DependencyInjection` depends on `DependencyInjection` | `CapabilityRulesTests` |
| Public surfaces: the implementation exposes one static registration class in `DependencyInjection` and only allowlisted composition option types. Each allowlisted type is listed by full name with its justification; the list is currently empty. Each must be a sealed class in `DependencyInjection` that the registration API takes as `Action<TOptions>`, and stale entries fail. Every public registration method is named `Add<Implementation><Capability>` after the implementation it installs. The framework-convention allowlist is empty. The contracts contain only public interfaces, records, and enums, and depend only on themselves and `System.*`. Neither project declares `InternalsVisibleTo` | `CapabilityRulesTests` |
| Composition roots: outside the capabilities, only a host's `Program` uses implementation types. A host calls one registration method of each implementation it references, exactly once, in `Program.cs` | `CompositionRootRulesTests` |
| Endpoint adapters: in executable hosts, each `*Endpoint` class maps exactly one endpoint from its static `Map` method. Its handler lambda receives the adapter from dependency injection, and the host registers it with `AddScoped`, `AddSingleton`, or `AddTransient`. No `Map{Get,Post,Put,Delete,Patch,Methods}` call occurs outside an adapter | `EndpointAdapterRulesTests` |

`ArchitectureRuleViolationTests` shows that the reference-direction, registration-call,
and endpoint-adapter checks report violations.
