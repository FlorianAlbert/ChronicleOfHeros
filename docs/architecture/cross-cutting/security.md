# Cross-cutting: security

Scope: authentication, authorization, browser protections, and transport-security mechanisms as implemented across hosts.
Load when: adding authentication or authorization, changing browser protections, or changing HTTPS settings.
Parent: [ARCHITECTURE.md](../../../ARCHITECTURE.md) · Neighbours: [localization.md](localization.md), [observability.md](observability.md), [../hosts/api.md](../hosts/api.md)

## Per host

| Host | Authentication | Authorization | Browser protections |
|---|---|---|---|
| API | Keycloak JWT bearer (realm `chronicleofheroes`, audience `chronicleofheroes-api`) | Middleware without policies | No application endpoints; shared Development health endpoints only |
| Web | Cookie session established through Keycloak OpenID Connect (authorization-code flow with PKCE, public client `chronicleofheroes-web`) | Any authenticated user can view `/profile` and start its profile actions; Operator policy protects user-list and account-creation pages and each account-management capability call | ASP.NET Core automatic CSRF protection (`Sec-Fetch-Site`/`Origin` checks) on HTTP form posts; login/logout additionally carry `RequireAntiforgeryTokenAttribute`; account management uses the authenticated Blazor server circuit; HTTPS redirection; HSTS outside Development |

The API has no protected operations yet. Web uses the signed ID token's
`application_roles` claim as its role claim type. Its Operator policy protects
both rendering and interactive capability calls of `/users` and `/users/create`;
unauthorized signed-in users are redirected to `/access-denied`. The authenticated
`/profile` page is available to every account role. No Player-only operations exist yet.

## Sign-in and sign-out

- **Sign in:** `POST /authentication/login` challenges the OpenID Connect scheme. Keycloak authenticates by username and password, runs required actions (the bootstrap Operator and newly enrolled users must replace their initial password and supply missing first/last names before sign-in completes) and redirects to `/signin-oidc`. Web then issues its authentication cookie and redirects to the validated local `returnUrl`.
- **Sign-in language:** Web sends its resolved display language as an OIDC hint, not an account setting. Keycloak owns locale selection and translations for its authentication pages ([localization](localization.md#keycloak-sign-in)).
- **Email:** Keycloak's built-in email profile attribute is optional and visible and editable only to realm administrators, not in first-sign-in forms or the account console. Email verification and email-based password recovery are off. The Web client has no `email` scope assigned.
- **Sign out:** `POST /authentication/logout` signs out of the cookie and the OpenID Connect scheme. Keycloak's end-session endpoint receives the saved `id_token` as hint, ends the Keycloak session, and returns through `/signout-callback-oidc` to `/`.
- **Display name:** inbound claims are not mapped. `preferred_username` is the name claim; the header shows the `name` claim when present.
- **Authentication appearance:** the realm selects the repository-owned `chronicleofheros` login theme. It inherits Keycloak's templates, messages, validation, and scripts, adding frontend-matched styling and a product wordmark to sign-in, required-action, and authentication information/error pages. It changes no authentication flow or enabled account features; admin, account-console, and email themes remain Keycloak defaults.

## Cookies

- The display-language preference cookie ([localization.md](localization.md)) carries no identity.
- The ASP.NET Core authentication cookie (default `.AspNetCore.Cookies` name and options, chunked when large) carries the signed-in principal and, because `SaveTokens = true`, the OIDC tokens, encrypted with the default Data Protection keys. Short-lived OpenID Connect nonce and correlation cookies exist during sign-in.
- CSRF protection is header-based, so there is no antiforgery cookie or form token.

## Account creation

Web installs the [account-management capability](../capabilities/account-management/components.md).
Its confidential Keycloak client uses a server-held administration secret, separate
from browser sign-in. Ordinary Operator users do not receive Keycloak administrative
roles. The application enforces Operator authorization before invoking provisioning.

Creation accepts no email and defaults to Player on, Operator off. The selections
are independent, including both off. A random temporary password is returned only
after account provisioning succeeds and is never recoverable through the application.
The initial SSR response uses `Cache-Control: no-store` and `Pragma: no-cache`.
Creation runs interactively on the server, checking Operator authorization on each
submission and returning credentials only to that component's live result.
Credentials are absent from prerendered HTML, URLs, cookies, browser storage, and logs.
**Done** or the Escape key removes the credential dialog and triggers full
navigation to `/users`. The dialog copies either value to the clipboard only
when its copy button is pressed; closing the dialog does not clear the clipboard.
On `pagehide`, any remaining credential panel is emptied so
the secrets leave the DOM before browser-history restoration; the empty panel
remains as a marker. When a page with that marker is restored from the
back/forward cache, it reloads, creating a fresh component rather than restoring
credential state.
The Operator records and delivers the credentials outside the application. Keycloak
stores the password credential and requires `UPDATE_PASSWORD` at first sign-in.

## Account administration

The Operator-only `/users` list is the account-management navigation entry point.
Listing, role/status edits, deletion, and password resets use the same server-held administration
client as creation. Each interactive operation checks the Operator policy.
Web obtains the actor ID from the authenticated `sub` claim, never from editable
form data. The capability rejects attempts to disable/delete that account,
remove its Operator role, or reset its password. The corresponding UI controls
remain visible but disabled when the Operator selects their own account.
The Operator's own Player role remains editable. Deletion and password reset
require confirmation naming the account.

Password reset generates a fresh temporary password using the same cryptographic
randomness as creation and discloses it only after Keycloak confirms success.
The live result has the same no-cache, no-storage, credential-free logging, and
history protections and dialog dismissal behavior as creation. Failure returns no
password and explicitly warns that the reset may have applied. No automatic retry
is made. Operators can reset only other users' passwords. Keycloak requires
replacement before the next sign-in completes, preserving other required actions and account
settings. Reset does not revoke existing Keycloak sessions or Web cookies.

The list's sign-in setup label reflects Keycloak required actions rather
than historical login evidence. No login tracking or session redesign is added.
Role/status edits affect Keycloak settings; existing Web cookie principals are
not refreshed or revoked by these operations.

## Personal profile

The authenticated `/profile` page displays the signed-in username and the
first/last-name claims from the Web cookie, with `Cache-Control: no-store`.
Username is read-only. CSRF-protected `POST /profile/actions` requests start
profile edits and password changes through Keycloak's OIDC
application-initiated `UPDATE_PROFILE` and `UPDATE_PASSWORD` actions,
respectively, and return to `/profile`. Password changes send `prompt=login`,
so Keycloak authenticates the user again before accepting a new password.
Web does not receive or handle password values and does not use its
confidential account-administration client for personal profile changes.
Email remains unavailable to users. There is no in-app password recovery for
the only Operator; another Operator can reset the password, or an administrator
must recover access through Keycloak or reinitialize its realm and database.

## Transport

- The API and Web launch profiles declare only `https` URLs (`https://localhost:7043`, `https://localhost:7098`); neither host has a plain-HTTP endpoint or `http` profile. The AppHost therefore gives each project resource a single `https` endpoint ([../system/deployment.md](../system/deployment.md)).
- Web calls `UseHttpsRedirection()` and, outside Development, `UseHsts()`. The API has neither.
- Web receives `https` service-discovery entries for `keycloak` and `api` ([../system/deployment.md](../system/deployment.md)) but makes no calls to the API. It calls the Keycloak Admin API over HTTPS only. Both hosts resolve the Keycloak authority over HTTPS only.

## Known deviations

- The current first-run/development realm import creates a Keycloak user with Player and Operator realm roles from Aspire parameters and requires `UPDATE_PASSWORD`. Only Keycloak receives the secret bootstrap password. This user is not Keycloak's `master`-realm administrator. The import skips an existing realm; it is not a tracked, verified production setup.
