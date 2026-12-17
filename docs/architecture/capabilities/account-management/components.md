# Account management: components

Scope: account creation and administration, their contracts, internal layers, and Keycloak integration.
Load when: changing account management, identity-provider administration, or capability composition.
Parent: [ARCHITECTURE.md](../../../../ARCHITECTURE.md) · Neighbours: [../../hosts/web.md](../../hosts/web.md), [../../cross-cutting/security.md](../../cross-cutting/security.md)

## Layers

```mermaid
%% verify: capability-layers:accountmanagement
flowchart LR
    contracts["ChronicleOfHeros.AccountManagement.Contracts"]
    domain["ChronicleOfHeros.AccountManagement.Keycloak.Domain"]
    application["ChronicleOfHeros.AccountManagement.Keycloak.Application"]
    infrastructure["ChronicleOfHeros.AccountManagement.Keycloak.Infrastructure"]
    registration["ChronicleOfHeros.AccountManagement.Keycloak.DependencyInjection"]
    application --> contracts
    application --> domain
    infrastructure --> contracts
    infrastructure --> application
    infrastructure --> domain
    registration --> contracts
    registration --> application
    registration --> infrastructure
```

```mermaid
classDiagram
    class IUserAdministration {
        <<interface>>
        +CreateAsync(CreateUserRequest) CreateUserResult
        +ListAsync() UserListResult
        +UpdateAsync(string, UpdateUserRequest) UserManagementStatus
        +DeleteAsync(string, string) UserManagementStatus
        +ResetPasswordAsync(string, string) ResetPasswordResult
    }
    class UserAdministration {
        <<service>>
    }
    class IAccountAdministration {
        <<interface>>
        +CreateAsync(NewAccount) CreateUserResult
        +ListAsync() UserListResult
        +UpdateAsync(UpdateUserRequest) UserManagementStatus
        +DeleteAsync(string) UserManagementStatus
        +ResetPasswordAsync(string) ResetPasswordResult
    }
    class NewAccount {
        <<rule>>
    }
    class KeycloakAccountAdministration {
        <<service>>
    }
    class KeycloakAccountManagementExtensions {
        <<registration>>
    }
    UserAdministration ..|> IUserAdministration
    UserAdministration ..> NewAccount : validate
    UserAdministration --> IAccountAdministration
    KeycloakAccountAdministration ..|> IAccountAdministration
    KeycloakAccountManagementExtensions ..> UserAdministration : register
    KeycloakAccountManagementExtensions ..> KeycloakAccountAdministration : register
```

`UserAdministration` normalizes names and validates basic length/username constraints.
Keycloak additionally enforces its realm user-profile validators. `CreateUserResult`
distinguishes invalid input, duplicate usernames, and provisioning failure; only
success contains a username and temporary password. Its string representation
omits credentials.

## Creation flow

```mermaid
sequenceDiagram
    participant Operator
    participant Web as CreateUser InteractiveServer page
    participant Administration as UserAdministration
    participant Provider as KeycloakAccountAdministration
    participant Keycloak
    Operator->>Web: Submit form over authenticated server circuit
    Web->>Web: Form validation and Operator authorization
    Web->>Administration: CreateAsync(details and selected roles)
    Administration->>Provider: CreateAsync(validated account)
    Provider->>Keycloak: Client-credentials token
    Provider->>Keycloak: Resolve selected realm roles
    Provider->>Keycloak: Create disabled account with temporary password
    Provider->>Keycloak: Assign selected roles
    Provider->>Keycloak: Enable account
    Provider-->>Web: Successful result and temporary password
    Web-->>Operator: Non-cacheable one-time credential dialog
```

The password has 128 bits of cryptographic randomness (32 hexadecimal characters).
Keycloak receives a temporary password and `UPDATE_PASSWORD`; it completes no
application sign-in until the user replaces it. Enrollment does not collect email.
Blank names are normalized to null and omitted from the creation payload. Names are optional
for administrators; Keycloak's user-profile requirements prompt for missing first
and last names before sign-in completes.
All four Player/Operator combinations are valid. Public registration remains off.

The administration HTTP client retains service discovery but removes inherited
resilience handlers: mutating calls are not automatically retried. Failures are
logged without credentials, payloads, or response bodies and return no password.
After a created account's ID is known, a failed provisioning operation attempts
deletion under a separate 15-second cancellation budget. Cleanup failure is
logged with the account ID for administrator intervention. A lost creation
response may leave a disabled account whose ID was not received; a lost enable
response or failed cleanup may require administrator inspection. The UI reports
this uncertainty instead of claiming the account was created.

Registration validates `KeycloakAdministration:ClientSecret` at startup. Only the registration class `KeycloakAccountManagementExtensions`, with its
parameterless `AddKeycloakAccountManagement()`, is a public implementation type.
Password resets use the same registration and administration client.

## Administration flow

```mermaid
sequenceDiagram
    participant Operator
    participant Web as Users InteractiveServer page
    participant Administration as UserAdministration
    participant Provider as KeycloakAccountAdministration
    participant Keycloak
    Operator->>Web: Open list or submit account settings/deletion
    Web->>Web: Check Operator authorization and obtain authenticated subject
    Web->>Administration: ListAsync / UpdateAsync / DeleteAsync
    Administration->>Administration: Reject self-disable, self-delete, or own Operator-role removal
    Administration->>Provider: Allowed operation
    Provider->>Keycloak: Client-credentials token
    Provider->>Keycloak: List accounts and roles / change selected roles and enabled status / delete account
    Provider-->>Web: List or explicit operation outcome
    Web->>Administration: Reload list after mutation
    Web-->>Operator: Current settings and localized outcome
```

Listing reads every Keycloak user page in batches of 100, excludes service accounts,
loads Player/Operator realm-role mappings, and sorts usernames case-insensitively.
`UserSummary.SetupPending` reflects nonempty Keycloak `requiredActions`; the UI
labels this sign-in setup, including after password reset, not proof of a historical login. Login events
are not retained and no persistent last-login/activity information is exposed.

Updates independently add or remove the two application roles, preserving unrelated
realm roles, then set the account's enabled status. `UserAdministration` compares
the target ID with the authenticated Operator subject supplied by Web. Operators
may change their own Player role, but cannot disable/delete themselves, remove
their own Operator role, or reset their own password. Both the UI and this
application service enforce these rules. Password reset calls include the
authenticated Operator subject so the capability can reject self-resets.

`UserManagementStatus` distinguishes success, a missing target, self-protection,
and provider failure. Failed list results contain no partial list. Mutations are
not retried or rolled back; errors explicitly report that some settings may have
applied, and Web reloads the provider state. All administration uses the existing
server-side confidential client and credential-free failure logging.

## Password reset flow

```mermaid
sequenceDiagram
    participant Operator
    participant Web as Users InteractiveServer page
    participant Administration as UserAdministration
    participant Provider as KeycloakAccountAdministration
    participant Keycloak
    Operator->>Web: Request reset, then confirm the named account
    Web->>Web: Check Operator authorization
    Web->>Administration: ResetPasswordAsync(operatorId, userId)
    Administration->>Provider: ResetPasswordAsync(userId)
    Provider->>Keycloak: Client-credentials token and read account username
    Provider->>Keycloak: PUT user reset-password with temporary credential
    Keycloak-->>Provider: Outcome
    Provider-->>Web: Outcome; username and password only on success
    Web-->>Operator: One-time credential dialog for external delivery
```

Resets generate passwords with the same 128-bit cryptographic randomness as
creation. Keycloak's temporary credential sets `UPDATE_PASSWORD` without replacing
other required actions, profile, roles, or enabled status. Operators can reset
passwords only for other accounts; the capability rejects self-resets even if
called outside the UI. Existing sessions are not revoked.

`ResetPasswordResult` distinguishes success, a missing account, self-protection,
and provider failure using `UserManagementStatus`; its string representation omits credentials.
The operation is not retried. A failed or lost response discloses no credential,
even if Keycloak applied the reset. Web explains this uncertainty and requires a
fresh request and confirmation for another reset. On success, the Web page opens
the credential dialog after the confirmation closes. Dismissing it removes the
password and fully reloads the list; browser-history protections also cover the
user-list page.
