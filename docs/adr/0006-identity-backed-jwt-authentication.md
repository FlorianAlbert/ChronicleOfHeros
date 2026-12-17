# Keycloak authentication and Operator-mediated account management

Status: Accepted

Keycloak owns username/password accounts and authentication. Operators use the
account-management capability to list and create accounts, change their roles
and enabled status, delete them, and reset other users' passwords. Operators
cannot disable or delete their own account, remove their own Operator role, or
reset their own password.
Player and Operator are independent
optional roles. Creation and confirmed password resets generate a temporary
credential for out-of-application delivery, disclosed only in the live operation
result; Keycloak requires password replacement before the next sign-in completes.
Every authenticated user manages their profile from Web's `/profile` page.
Keycloak's OIDC application-initiated `UPDATE_PROFILE` and `UPDATE_PASSWORD`
actions own profile edits and password changes; password changes require fresh
authentication, and both actions return the user to Web. The username is
read-only, and email remains unavailable to users. Password resets preserve
account settings and other required actions and do not revoke existing sessions.
Sign-in uses the username. Keycloak retains its built-in email attribute for
realm administrators only.
Names are optional during creation; Keycloak's user-profile requirements prompt
for missing first and last names before sign-in completes. The application does
not issue custom authentication tokens.

The capability has transport-neutral contracts and a Keycloak implementation.
Web installs it and invokes it server-to-server rather than introducing an
application API hop solely for identity administration. Web requires Operator
authorization on both account-management pages and before each interactive
capability call. HTTP browser mutations require CSRF validation; interactive
account management uses the authenticated Blazor server circuit. Public
self-registration remains disabled.

A separate confidential service-account client performs Keycloak administration
over HTTPS. Its secret is supplied to Web and Keycloak only. The browser sign-in
client remains public with authorization-code flow and PKCE; application
Operators are not granted Keycloak administrator permissions.

The API validates Keycloak bearer tokens. Web establishes its cookie session
through OpenID Connect as described in ADR 0004.

This replaces the previous ASP.NET Core Identity/custom JWT decision. Password
recovery by email is not implemented by the capability. Rate limiting, production
deployment, and session redesign are outside this decision.

There is no application recovery path for the only Operator. Another Operator
must reset their password; otherwise, recovery requires external Keycloak
administration or reinitializing the realm and database. Redeploying the app
with new bootstrap credentials alone does not replace an existing imported realm.

There is no application recovery path for the only Operator. Another Operator
must reset their password; otherwise, recovery requires external Keycloak
administration or reinitializing the realm and database.
