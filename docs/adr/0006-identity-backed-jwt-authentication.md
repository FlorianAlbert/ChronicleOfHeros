# Keycloak authentication and Operator-mediated account management

Status: Accepted

Keycloak owns username/password accounts and authentication. Operators use the
account-management capability to list and create accounts, change their roles
and enabled status, and delete them. Operators cannot disable or delete their
own account or remove their own Operator role. Player and Operator are independent
optional roles. Creation generates a temporary credential for
out-of-application delivery, disclosed only in the creation result; Keycloak
requires password replacement before sign-in completes. Sign-in uses the username.
Email is not collected in user-facing flows or shared with Web; Keycloak retains
the built-in attribute for realm administrators only.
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
resets and credential recovery are not implemented by the capability. Rate
limiting, production deployment, and session redesign are outside this decision.
