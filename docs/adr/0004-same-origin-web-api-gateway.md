# Keycloak OIDC browser authentication

Status: Accepted

Keycloak authenticates users and owns their username/password accounts. The API
validates Keycloak bearer tokens. It remains an internal service; Web currently
makes no application API calls.

Web establishes the browser session through Keycloak OpenID Connect using the
authorization-code flow with PKCE. The ASP.NET Core authentication cookie
carries the signed-in principal and saved OIDC tokens, protected with ASP.NET
Core Data Protection.

On sign-out, Web clears the authentication cookie and signs out of the OpenID
Connect scheme. The OIDC handler uses the saved ID token as a hint to end the
Keycloak session through RP-initiated logout. Web does not maintain a Redis
session or an application-managed API token refresh/revocation flow.

Account administration is a separate server-to-server integration: Web uses a
confidential Keycloak client to manage accounts. This does not grant application
Operators Keycloak administration permissions.

Browser mutations require CSRF protection, and browser traffic uses HTTPS.
