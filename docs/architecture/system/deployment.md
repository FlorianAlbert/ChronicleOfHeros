# System: deployment

Scope: the Aspire AppHost resource graph: resources, parameters, references, start order, and health checks.
Load when: changing `src/ChronicleOfHeros.AppHost/AppHost.cs`, adding a resource or parameter, or changing start order or configuration flow between hosts.
Parent: [ARCHITECTURE.md](../../../ARCHITECTURE.md) · Neighbours: [context.md](context.md), [../flows/startup.md](../flows/startup.md), [../cross-cutting/observability.md](../cross-cutting/observability.md)

`ChronicleOfHeros.AppHost` declares the graph in `AppHost.cs`. It has no project references; it adds projects by path with `AddDotnetProject`.

```mermaid
flowchart LR
    postgres["postgres<br/>PostgreSQL"]
    keycloakdb["keycloakdb"]
    keycloak["keycloak"]
    api["api<br/>ChronicleOfHeros.Api"]
    web["web<br/>ChronicleOfHeros.Web"]
    postgres --> keycloakdb
    keycloak --> keycloakdb
    api --> keycloak
    web --> keycloak
    web --> api
```

## Resources

<!-- verify: aspire-resources -->
| Resource | Declared by | Parent | Project | References | Waits for | Health check |
|---|---|---|---|---|---|---|
| postgres | AddPostgres | - | - | - | - | - |
| keycloakdb | AddDatabase | postgres | - | - | - | - |
| keycloak | AddKeycloak | - | - | - | - | - |
| api | AddDotnetProject | - | ChronicleOfHeros.Api | keycloak | keycloak | http /health |
| web | AddDotnetProject | - | ChronicleOfHeros.Web | keycloak, api | keycloak, api | http /health |

- `WithReference(api)` gives Web a service-discovery entry for `api` over its single `https` endpoint. Web does not use it yet.
- The API and Web launch profiles declare only `https` URLs, so each project resource has a single `https` endpoint and no plain-HTTP endpoint. Both health checks poll `/health` on that endpoint.
- API waits for Keycloak; Web waits for Keycloak and API health. `/health` exists only in the Development environment ([../cross-cutting/observability.md](../cross-cutting/observability.md)).
- Keycloak uses `keycloakdb` through `WithPostgres` and imports `Keycloak/chronicleofheroes-realm.json` on startup. No application database, migration host, explicit persistent lifetime, or data volume is declared.
- AppHost bind-mounts its `Keycloak/themes/chronicleofheros` directory read-only at `/opt/keycloak/themes/chronicleofheros`. The realm import selects that login theme; it inherits Keycloak's `keycloak` theme and adds local CSS and the product wordmark without replacing templates. Keep the theme directory available on the container host when using this bind-mount configuration outside local development.
- `WEB_PUBLIC_ORIGIN` comes from `web.GetEndpoint("https").PrimaryBrowserOrigin`. This deferred browser-facing origin is not rewritten to a container address and does not require Web to start before Keycloak.

## Parameters

<!-- verify: aspire-parameters -->
| Parameter | Secret | Consumed as |
|---|---|---|
| bootstrap-operator-username | no | keycloak:CHRONICLE_BOOTSTRAP_USERNAME |
| bootstrap-operator-password | yes | keycloak:CHRONICLE_BOOTSTRAP_PASSWORD |
| account-management-client-secret | yes | keycloak:CHRONICLE_ACCOUNT_MANAGEMENT_SECRET, web:KeycloakAdministration__ClientSecret |

Configure the three parameters through AppHost user secrets or deployment configuration.
For local development:

```powershell
dotnet user-secrets set "Parameters:bootstrap-operator-username" "<username>" --project src\ChronicleOfHeros.AppHost
dotnet user-secrets set "Parameters:bootstrap-operator-password" "<temporary-password>" --project src\ChronicleOfHeros.AppHost
dotnet user-secrets set "Parameters:account-management-client-secret" "<random-client-secret>" --project src\ChronicleOfHeros.AppHost
```

The realm import uses native environment placeholders for the login/logout callback
URLs and initial Operator. It is initialization only: Keycloak skips an existing
realm entirely, including changed URLs, users and passwords. Update an existing
realm through Keycloak administration instead of expecting redeployment to apply
the import. Retain PostgreSQL storage separately when data must survive redeployment.

The import enables realm internationalization with English (`en`) and German
(`de`), defaulting to English. For an existing `chronicleofheroes` realm, apply
the same settings under **Realm settings > Localization**. No realm or database
recreation is needed.

For an existing `chronicleofheroes` realm, select **chronicleofheros** under
**Realm settings > Themes > Login theme** after starting Keycloak with the theme
mount. Do not delete the realm or its database to apply a theme change. The
account console, admin console, and email themes remain unchanged.

## Account-creation configuration

The imported confidential client `chronicleofheroes-account-management` enables
only client-credentials authentication. Its service-account user has the
`realm-management` roles `manage-users` and `view-realm`, permitting account
provisioning and realm-role lookup without `master`-realm administration.
Its secret is supplied only to Keycloak and Web, never to the public OIDC client
or API. Keycloak's database also retains this confidential client configuration.

For an existing realm, apply the following through Keycloak administration;
the realm import will not update it:

1. Create the confidential OpenID Connect client
   `chronicleofheroes-account-management`, enable service accounts, disable
   standard flow, implicit flow, and direct access grants, and set its secret to
   the `account-management-client-secret` parameter. Include the `roles` and
   `kc-admin-api` default scopes; Keycloak requires the latter's administration
   audience on tokens used with the Admin REST API.
2. Assign its service account the `realm-management` roles `manage-users` and
   `view-realm`. Do not grant those administration roles to ordinary users.
3. Add an **application roles** User Realm Role mapper to
   `chronicleofheroes-web`: claim `application_roles`, String type, multivalued,
   included in ID token, access token, and userinfo.
4. In **Realm settings > User profile**, make email optional and limit both
   view and edit permissions to administrators.
   Keep firstName and lastName required for users but optional for administrators,
   so Operators can omit them during creation and Keycloak requests missing names
   at first sign-in. Retain username validation.
5. Keep Player and Operator as independent realm roles, not composites of one
   another or of `default-roles-chronicleofheroes`. Keep public registration off.
6. Restart Web with the matching administration secret and sign in again to
   obtain the role claims. Never delete the realm or database to apply this change.

For username-only sign-in on an existing realm, apply the email permissions in
step 4 and make these additional changes in Keycloak administration:

- Under **Realm settings > Login**, turn off **Login with email**. Keep **Email as
  username**, **Verify email**, and **Forgot password** off.
- Under **Authentication > Required actions**, turn off **Verify Email** and keep
  **Update Email** off.
- Under **Clients > chronicleofheroes-web > Client scopes**, remove the `email`
  scope assignment. Sign out and back in to obtain fresh Web tokens.

These settings do not clear addresses already stored by Keycloak.
