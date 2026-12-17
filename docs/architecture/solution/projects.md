# Solution: projects

Scope: the projects in `ChronicleOfHeros.slnx`, their project references, and their production packages.
Load when: adding, removing, or renaming a project; changing a `<ProjectReference>`; adding a production NuGet package.
Parent: [ARCHITECTURE.md](../../../ARCHITECTURE.md) · Neighbours: [capabilities.md](capabilities.md)

`A --> B` means project A has a `<ProjectReference>` to project B.

```mermaid
%% verify: project-references
flowchart LR
    appHost["ChronicleOfHeros.AppHost"]
    api["ChronicleOfHeros.Api"]
    web["ChronicleOfHeros.Web"]
    serviceDefaults["ChronicleOfHeros.ServiceDefaults"]
    appHostTests["ChronicleOfHeros.AppHost.Tests"]
    architectureTests["ChronicleOfHeros.Architecture.Tests"]
    accountContracts["ChronicleOfHeros.AccountManagement.Contracts"]
    accountKeycloak["ChronicleOfHeros.AccountManagement.Keycloak"]
    accountKeycloakTests["ChronicleOfHeros.AccountManagement.Keycloak.Tests"]
    accountKeycloak --> accountContracts
    accountKeycloakTests --> accountContracts
    accountKeycloakTests --> accountKeycloak
    web --> accountContracts
    web --> accountKeycloak
    api --> serviceDefaults
    web --> serviceDefaults
    appHostTests --> appHost
    appHostTests --> web
    architectureTests --> api
    architectureTests --> appHost
    architectureTests --> serviceDefaults
    architectureTests --> web
```

| Project | Role | Production packages beyond the SDK |
|---|---|---|
| `ChronicleOfHeros.AppHost` | Aspire orchestrator; adds hosts by path, not by reference | `Aspire.Hosting.AppHost`, `Aspire.Hosting.Dotnet`, `Aspire.Hosting.Keycloak`, `Aspire.Hosting.PostgreSQL`, `CommunityToolkit.Aspire.Hosting.Keycloak.Extensions` |
| `ChronicleOfHeros.Api` | Executable ASP.NET Core host; currently only shared health endpoints | `Aspire.Keycloak.Authentication`, `Microsoft.Bcl.Cryptography` |
| `ChronicleOfHeros.Web` | Executable host: Blazor Web App | `Aspire.Keycloak.Authentication`, `Microsoft.Bcl.Cryptography` |
| `ChronicleOfHeros.AccountManagement.Contracts` | Transport-neutral account-creation and administration contracts | None |
| `ChronicleOfHeros.AccountManagement.Keycloak` | Account-management implementation using the Keycloak Admin API | `Microsoft.Extensions.Http.Resilience` |
| `ChronicleOfHeros.AccountManagement.Keycloak.Tests` | Account-management contract tests using real capability registration and scripted Keycloak HTTP responses | test only |
| `ChronicleOfHeros.ServiceDefaults` | Shared host defaults: telemetry, health, service discovery, resilience | `Microsoft.Extensions.Http.Resilience`, `Microsoft.Extensions.ServiceDiscovery`, `OpenTelemetry.*` (exporter, hosting, ASP.NET Core, HTTP, runtime) |
| `ChronicleOfHeros.AppHost.Tests` | Distributed-application and Playwright browser tests | test only |
| `ChronicleOfHeros.Architecture.Tests` | ArchUnitNET, project-file, and doc-conformance rules | test only |

- Package versions are central in `Directory.Packages.props`.
- API and Web temporarily reference `Microsoft.Bcl.Cryptography` 11.0.1 to
  override the vulnerable 11.0.0 dependency for
  [CVE-2026-128145](https://github.com/advisories/GHSA-jhxf-6qff-p2jg) pulled
  in by `Aspire.Keycloak.Authentication` for `net11.0`. Remove both direct
  references and the central version pin when that dependency resolves a
  patched version on its own.
- There is no shared or "common" project and no `ChronicleOfHeros.Web.Client` project.
- `tests/ChronicleOfHeros.Architecture.Tests` enforces project-reference rules and the capability rules listed in [capabilities.md § Enforced rules](capabilities.md#enforced-rules), and checks every verified architecture view against the code, in both directions ([../conventions.md § Verified views](../conventions.md#verified-views)).
