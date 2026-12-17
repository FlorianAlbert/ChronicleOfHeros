# System: context

Scope: who uses ChronicleOfHeros and which runtime parts and external systems exist today.
Load when: orienting in the system; changing actors, browser entry points, or external dependencies.
Parent: [ARCHITECTURE.md](../../../ARCHITECTURE.md) · Neighbours: [deployment.md](deployment.md), [../solution/projects.md](../solution/projects.md)

```mermaid
flowchart LR
    player["Player<br/>browser user"]
    operator["Operator<br/>account administrator"]
    web["ChronicleOfHeros.Web<br/>Blazor pages"]
    api["ChronicleOfHeros.Api<br/>ASP.NET Core host"]
    keycloak["Keycloak<br/>identity provider"]
    player --> web
    player -->|"sign in / sign out"| keycloak
    player -->|"manage own profile"| web
    web -->|"OpenID Connect"| keycloak
    api -->|"JWT validation"| keycloak
    operator -->|"list, create, and manage accounts"| web
    web -->|"account administration"| keycloak
```

- **Player** is a human who uses the browser to manage character data. They sign in and out through Keycloak; the Web header shows who is signed in.
- **Web** is the only application host meant for browsers. It renders the Blazor pages, holds the sign-in cookie, and currently makes no API calls.
- **Keycloak** (realm `chronicleofheroes`, backed by the `keycloakdb` PostgreSQL database) authenticates users. Browsers reach its login and logout pages directly during the OpenID Connect redirects.
- **API** currently exposes only the shared Development health endpoints; it validates Keycloak bearer tokens but has no protected or data operations.
- **Operator** lists, creates, and manages user accounts through Web. Player and Operator are independent
  account roles; either, both, or neither may be assigned during creation. Web
  calls Keycloak administration server-to-server through the account-management
  capability, and displays the generated credential only in the creation result.
  The user list is the navigation entry point for account management and links to
  creation. Operators can edit both roles and enabled status or delete other users,
  but cannot disable/delete themselves, remove their own Operator role, or reset
  their own password. Every signed-in user can manage profile details and change
  their password through Keycloak actions initiated from Web.
- PostgreSQL is provisioned only for Keycloak. The application does not yet
  store character data and has no database, relational model, or migrations of
  its own. [ADR 0002](../../adr/0002-postgresql-as-the-datastore.md) selects
  PostgreSQL for application-owned relational data.
- [Aspire AppHost](deployment.md) orchestrates the runtime parts for local development; no production deployment target is defined.
