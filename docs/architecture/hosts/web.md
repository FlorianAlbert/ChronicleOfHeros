# Hosts: Web

Scope: the `ChronicleOfHeros.Web` host: composition, request pipeline, render modes, endpoints and endpoint adapters, and Razor components.
Load when: changing the Web pipeline, a page or layout component, render modes, a Web endpoint, or how the browser reaches the API.
Parent: [ARCHITECTURE.md](../../../ARCHITECTURE.md) · Neighbours: [api.md](api.md), [../cross-cutting/localization.md](../cross-cutting/localization.md)

## Composition and pipeline

`Program.cs` (top-level statements), in order:

| Step | Code |
|---|---|
| Service defaults | `AddServiceDefaults()` ([../cross-cutting/observability.md](../cross-cutting/observability.md)) |
| Account management | `AddKeycloakAccountManagement()`; startup-validated server-side administration secret ([../capabilities/account-management/components.md](../capabilities/account-management/components.md)) |
| Razor components | `AddRazorComponents().AddInteractiveServerComponents()`; registers `ModalDialogHost` as a JavaScript root component (`modal-dialog-host`) |
| Localization | `AddLocalization()`, `MissingTranslationDiagnosticStringLocalizerFactory` as `IStringLocalizerFactory`, `RequestLocalizationOptions.ConfigureDisplayLanguages(["en-US", "de-DE"])` ([../cross-cutting/localization.md](../cross-cutting/localization.md)) |
| Endpoint adapters | `AddDisplayLanguageEndpoint(["en-US", "de-DE"])`, `AddAuthenticationEndpoints()` |
| Authentication | `AddKeycloakAuthentication()` (internal `Extensions/AuthenticationExtensions.cs`) registers: cookie default scheme, OpenID Connect challenge scheme; cookie access-denied path `/access-denied`; `AddKeycloakOpenIdConnect("keycloak", "chronicleofheroes")` with HTTPS authority, public client `chronicleofheroes-web`, authorization-code flow, the handler's default `openid` and `profile` scopes, `SaveTokens = true`, unmapped inbound claims, `preferred_username` as name claim, and `application_roles` as role claim; Operator policy requires role Operator; `AddCascadingAuthenticationState()` ([../cross-cutting/security.md](../cross-cutting/security.md)) |
| Error handling | Outside Development only: `UseExceptionHandler("/error")` and `UseHsts()`. Always: `UseStatusCodePagesWithReExecute("/not-found")` |
| Middleware | `UseHttpsRedirection()`, `UseRequestLocalization()`, `UseAuthentication()`, `UseAuthorization()`. ASP.NET Core's automatic CSRF protection is enabled implicitly; there is no explicit antiforgery middleware |
| Endpoints | `MapStaticAssets()`, `MapRazorComponents<App>().AddInteractiveServerRenderMode()`, `MapDisplayLanguageEndpoint()`, `MapAuthenticationEndpoints()`, `MapDefaultEndpoints()` |

The OpenID Connect redirect event adds `ui_locales` to authorization requests
using the UI culture already resolved by request localization
([localization](../cross-cutting/localization.md#keycloak-sign-in)).

The Web host has no server-side session store or Data Protection configuration of
its own. It references ServiceDefaults plus the account-management contracts and
implementation; only composition uses the implementation's registration API.
It calls no application API operation and exposes no forwarding route. The
account-management capability calls Keycloak administration server-to-server.
The AppHost's `api` service-discovery reference remains unused
([../system/deployment.md](../system/deployment.md)).

## Endpoints

| Route | Kind | Behavior |
|---|---|---|
| `/`, `/error`, `/not-found` | Razor pages | Static server-side rendering |
| `GET /users` | `Users` Razor page | Operator-only InteractiveServer account card list with a side panel for the selected account; checks authorization before listing and every mutation, calls `IUserAdministration`, reloads settings after updates/deletion, and displays one-time credentials after confirmed password resets |
| `GET /users/create` | `CreateUser` Razor page | Operator-only InteractiveServer form; each interactive submission validates input and authorization, invokes `IUserAdministration.CreateAsync`, and renders localized errors or one-time credentials without redirecting secrets |
| `GET /profile` | `Profile` Razor page | Authenticated static page for every account role; displays username and name claims without caching and offers Keycloak profile/password actions |
| `POST /profile/actions` | `ProfileActionEndpoint` adapter | Requires authentication and the CSRF check; accepts only the fixed `edit` and `change-password` actions and challenges the OpenID Connect scheme with the corresponding Keycloak application-initiated action |
| `/access-denied` | `AccessDenied` Razor page | Localized permission-denied page |
| `POST /display-language` | `DisplayLanguageEndpoint` adapter | Binds `locale` and `returnUrl` from the form, so a request failing the automatic CSRF check is rejected with 400; stores the chosen culture in a cookie when supported, redirects (302) to a validated local return path ([../cross-cutting/localization.md](../cross-cutting/localization.md)) |
| `POST /authentication/login` | `LoginEndpoint` adapter | Requires the CSRF check; binds `returnUrl` from the form and starts the OpenID Connect challenge, returning to the validated local return path after sign-in |
| `POST /authentication/logout` | `LogoutEndpoint` adapter | Requires the CSRF check; signs out of the cookie and OpenID Connect schemes, which ends the Keycloak session, then returns to `/` |
| `/signin-oidc`, `/signout-callback-oidc` | OpenID Connect handler | Callback paths registered as the realm's redirect and post-logout redirect URIs |
| `/health`, `/alive` | `MapDefaultEndpoints` | Development only |

The launch profile `https` listens on `https://localhost:7098` only; there is no plain-HTTP URL or `http` profile.

## Endpoint adapters

```mermaid
classDiagram
    direction LR
    class DisplayLanguageEndpointExtensions {
        <<registration>>
        +AddDisplayLanguageEndpoint(WebApplicationBuilder, string[])
        +MapDisplayLanguageEndpoint(WebApplication)
    }
    class DisplayLanguageEndpoint {
        <<endpoint>>
    }
    class DisplayLanguageRequestCultureProvider
    class AuthenticationEndpointExtensions {
        <<registration>>
        +AddAuthenticationEndpoints(WebApplicationBuilder)
        +MapAuthenticationEndpoints(WebApplication)
    }
    class LoginEndpoint {
        <<endpoint>>
    }
    class LogoutEndpoint {
        <<endpoint>>
    }
    class ProfileActionEndpoint {
        <<endpoint>>
    }
    class LocalReturnPath
    DisplayLanguageEndpointExtensions ..> DisplayLanguageEndpoint : register, map
    DisplayLanguageEndpoint ..> DisplayLanguageRequestCultureProvider : PreferenceCookieName
    AuthenticationEndpointExtensions ..> LoginEndpoint : register, map
    AuthenticationEndpointExtensions ..> LogoutEndpoint : register, map
    AuthenticationEndpointExtensions ..> ProfileActionEndpoint : register, map
    DisplayLanguageEndpoint ..> LocalReturnPath : GetSafe
    LoginEndpoint ..> LocalReturnPath : GetSafe
```

- All types are internal, in `ChronicleOfHeros.Web.Endpoints`, each in its own file. Each endpoint adapter maps exactly one endpoint and is registered as scoped: `AddDisplayLanguageEndpoint` builds the display-language adapter from the supported cultures; `AddAuthenticationEndpoints` registers `LoginEndpoint`, `LogoutEndpoint`, and `ProfileActionEndpoint`.
- Each adapter's static `Map(IEndpointRouteBuilder)` maps its route to a lambda that receives the adapter from DI, plus any `[FromForm]` values, and calls its private `Handle`.
- `LoginEndpoint` and `LogoutEndpoint` add `RequireAntiforgeryTokenAttribute` metadata, so both posts require the CSRF check even without bound form values.
- `ProfileActionEndpoint` accepts only its two fixed action names, requires authentication and the CSRF check, and carries the selected Keycloak action in protected OIDC state; the redirect event adds `kc_action` and requires `prompt=login` for password changes.
- `LocalReturnPath.GetSafe` owns the return-path validation: it returns the value only when it is a decoded local path without backslashes or protocol-relative prefixes, and `/` otherwise.

## Render modes

- Pages render statically by default. `CreateUser` and `Users` opt into `@rendermode InteractiveServer` for account management. `App.razor` loads `blazor.web.js`, so enhanced navigation applies.
- The interactive server renderer is registered and its endpoints mapped (`AddInteractiveServerComponents`, `AddInteractiveServerRenderMode`).
- `App.razor` contains a static, persistent `#modal-dialog-outlet`. An interactive component mounts `ModalDialogHost` on demand into that outlet through `Blazor.rootComponents.add`, in the caller's existing circuit. Static-only pages do not start a circuit or mount a host; the app shell remains static.
- There is no WebAssembly client project or render mode.

```mermaid
sequenceDiagram
    participant Caller as Interactive caller
    participant Manager as Circuit-scoped ModalDialogManager
    participant Browser as modal-dialog-host.js and Blazor
    participant Host as ModalDialogHost in the same circuit
    Caller->>Manager: Request a dialog, even from a child of a static page
    Manager->>Browser: Mount the registered JavaScript root in the static outlet
    Browser->>Host: Blazor creates the host in the existing circuit
    Host->>Manager: Read the active dialog request
    Host-->>Browser: Render the dialog
    alt Dialog completes or is dismissed
        Host->>Manager: Complete the request
    else Caller is disposed
        Caller->>Manager: Cancel the request
    end
    Manager->>Browser: Dispose the root and remove its element
    Manager-->>Caller: Return the typed result
```

## Components

```mermaid
flowchart TD
    App["App.razor<br/>html lang, ReconnectModal, blazor.web.js"] --> Routes["Routes.razor<br/>Router, NotFoundPage = NotFound"]
    Routes --> MainLayout["Layout/MainLayout.razor"]
    MainLayout --> NavMenu["Layout/NavMenu.razor<br/>SectionOutlets PageLinks, Actions"]
    NavMenu --> Selector["Layout/DisplayLanguageSelector.razor<br/>form POST /display-language"]
    NavMenu --> AuthStatus["Layout/AuthenticationStatus.razor<br/>AuthorizeView, form POST /authentication/login or /logout"]
    MainLayout --> Pages["Pages: Home /, Error /error, NotFound /not-found"]
    MainLayout --> CreateUser["Pages/CreateUser.razor<br/>Operator-only InteractiveServer form"]
    MainLayout --> Users["Pages/Users.razor<br/>Operator-only InteractiveServer user list"]
    Users --> UserList["Accounts/UserList.razor<br/>Account cards and selection"]
    Users --> UserEditor["Accounts/UserAccountEditor.razor<br/>Roles and account-access draft"]
    App --> DialogOutlet["Static #modal-dialog-outlet<br/>persistent across enhanced navigation"]
    CreateUser --> DialogManager["Shared/ModalDialogManager.cs<br/>Single active typed request"]
    Users --> DialogManager
    DialogManager --> HostMount["modal-dialog-host.js<br/>mounts root in caller's circuit"]
    HostMount --> DialogOutlet
    HostMount --> DialogHost["Shared/ModalDialogHost.razor<br/>on-demand JavaScript root"]
    DialogHost --> DialogManager
    DialogHost --> Modal["Shared/ModalDialogFrame.razor<br/>Native modal lifecycle and Escape"]
    DialogHost --> Dialog["Active ModalDialog&lt;TResult&gt;<br/>Concrete dialog content"]
    Dialog --> Confirmation["Shared/ConfirmationDialog.razor<br/>Localized confirmation actions"]
    Dialog --> Credentials["Shared/OneTimeCredentialDialog.razor<br/>One-time credential display and copy actions"]
    MainLayout --> AccessDenied["Pages/AccessDenied.razor"]
    Pages -.->|"SectionContent"| NavMenu
```

- `App.razor` sets `<html lang>` from the current UI culture and cascades `OriginalPathAndQuery` from the status-code re-execute feature. The selector and the sign-in form post that path, or else the current path, query, and fragment, as `returnUrl`.
- `AuthenticationStatus` renders statically on every page, first in the navigation actions. Anonymous users see a **Sign in** button. Signed-in users see a localized greeting ("Hi, {name}!") with the `name` claim, falling back to `User.Identity.Name` (`preferred_username`) when it is empty, and a **Sign out** button.
- `Routes` uses `AuthorizeRouteView` and an `AccessDenied` unauthorized view. The
  navigation shows **Users** only to Operators, including on the landing page.
  The user list links to **Create user**; navigation does not link directly to creation.
  Endpoint authorization also protects direct list/creation requests; interactive
  handlers check the Operator policy against the cascading authentication state
  before every capability call.
- `CreateUser` owns a `CreateUserForm` initialized with Player on/Operator off.
  `DataAnnotationsValidator` runs its localized `IValidatableObject` validation.
  Submission is disabled until the component is interactive and while creation
  is pending; the handler also rejects duplicate submissions. Names are optional
  during creation; no email field exists. A successful live result opens the
  shared `OneTimeCredentialDialog`; credentials are never embedded in prerendered
  HTML. The initial response is non-cacheable. The form provides a back-to-list link.
  `one-time-credentials.js` empties `[data-one-time-credentials]` panels on
  `pagehide` and reloads any page restored from the back/forward cache that still
  contains such a panel.
- `Users` loads accounts after becoming interactive, with a non-cacheable initial
  response. It owns authorization, loading, selection, per-account `UserEditModel`
  drafts, serialized mutations, and operation results; it requests confirmations
  through the modal manager.
  `UserList` renders account cards and raises selection callbacks.
  `UserAccountEditor` edits an `UpdateUserRequest` draft through two-way binding
  and raises save, reset, and delete callbacks without calling the capability.
  Each account card shows username, roles, an enabled status dot, and a
  badge while Keycloak sign-in setup is pending, including after password reset. Selecting a card opens a
  side panel that edits Player, Operator, and enabled status through **Save**, and
  offers confirmed **Reset password** and **Delete** in a danger zone.
  Password-reset confirmation names the selected account. After a successful
  reset, the confirmation closes before the page requests the credential dialog
  for external delivery. Account selection is disabled while the dialog is open.
  When Operators select their own account, the **Reset password** and **Delete**
  buttons, Operator checkbox, and account-access switch remain visible but disabled.
  The capability rejects the same operations using the authenticated subject.
  Operations are serialized while pending; failures are localized and settings
  reload after mutations. Failed listing offers **Retry**, not an empty success-shaped list.
- `ModalDialogManager` is scoped to the interactive circuit and permits one
  active dialog request; overlapping requests fail explicitly.
  `modal-dialog-host.js` also disposes active roots when circuit reconnection
  begins, clearing sensitive dialog content before a circuit is paused. Pages
  never call the manager's generic `ShowAsync` directly: each concrete dialog exposes
  a static, strongly typed `ShowAsync(ModalDialogManager, ...)` that builds its own
  parameter dictionary and selects its frame CSS class before calling the
  manager. `Users` and `CreateUser` cancel their pending dialog requests when
  disposed, so enhanced navigation removes any active dialog content, including
  one-time credentials. The host renders the active concrete `ModalDialog<TResult>`
  through Blazor's dynamic component renderer, and cancels any pending request
  when the host is disposed. Concrete dialog types inherit the abstract
  `ModalDialog` contract and own their content and behavior. The generic contract
  returns a typed result and supplies unique accessibility IDs to the host.
- `ModalDialogFrame` stays mounted in the host and owns the collocated JavaScript
  module, `showModal()`/`close()`, Escape callbacks, and module disposal.
  Consecutive requests reopen the native frame so each dialog gets its own initial focus.
  `ConfirmationDialog` owns its localized Cancel action, confirmation behavior,
  and busy-state cancellation guard. Native modality keeps background controls
  inert, initially focuses Cancel, and restores focus to the trigger after closing.
  `OneTimeCredentialDialog` owns the credential labels, warnings, and copy controls;
  its caller supplies the heading, success message, username, and temporary
  password. **Done** and the Escape key both dismiss the dialog and remove its
  contents; the caller then navigates fully to `/users`. The browser script handles
  explicit clipboard writes and protects credential panels on history navigation.
- `Home` is a static landing page with a hard-coded example character record; its navigation links are in-page anchors. It contributes no navigation actions.
- Every component rendering application-owned text injects `IStringLocalizer<Self>`
  and owns a neutral (English) `.resx` and a `.de-DE.resx` beside it; the text-free
  `ModalDialogFrame` renders the active dialog content. The selector also uses
  `SharedResources` for language names.
