# Account management: components

Scope: account creation, its contract, internal layers, and Keycloak provisioning.
Load when: changing account creation, identity-provider administration, or capability composition.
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
    class IUserRegistration {
        <<interface>>
        +CreateAsync(CreateUserRequest) CreateUserResult
    }
    class UserRegistration {
        <<service>>
    }
    class IAccountProvisioner {
        <<interface>>
        +CreateAsync(NewAccount) CreateUserResult
    }
    class NewAccount {
        <<rule>>
    }
    class KeycloakAccountProvisioner {
        <<service>>
    }
    class AccountManagementExtensions {
        <<registration>>
    }
    UserRegistration ..|> IUserRegistration
    UserRegistration ..> NewAccount : validate
    UserRegistration --> IAccountProvisioner
    KeycloakAccountProvisioner ..|> IAccountProvisioner
    AccountManagementExtensions ..> UserRegistration : register
    AccountManagementExtensions ..> KeycloakAccountProvisioner : register
```

`UserRegistration` normalizes names and validates basic length/username constraints.
Keycloak additionally enforces its realm user-profile validators. `CreateUserResult`
distinguishes invalid input, duplicate usernames, and provisioning failure; only
success contains a username and temporary password. Its string representation
omits credentials.

## Creation flow

```mermaid
sequenceDiagram
    participant Operator
    participant Web as CreateUser InteractiveServer page
    participant Registration as UserRegistration
    participant Provisioner as KeycloakAccountProvisioner
    participant Keycloak
    Operator->>Web: Submit form over authenticated server circuit
    Web->>Web: Form validation and Operator authorization
    Web->>Registration: CreateAsync(details and selected roles)
    Registration->>Provisioner: CreateAsync(validated account)
    Provisioner->>Keycloak: Client-credentials token
    Provisioner->>Keycloak: Resolve selected realm roles
    Provisioner->>Keycloak: Create disabled account with temporary password
    Provisioner->>Keycloak: Assign selected roles
    Provisioner->>Keycloak: Enable account
    Provisioner-->>Web: Successful result and temporary password
    Web-->>Operator: Non-cacheable one-time credential display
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

Registration validates `KeycloakAdministration:ClientSecret` at startup. Only the
registration API and its provider-selection options are public implementation types.
Listing, later role edits, password resets, and credential recovery are not implemented.
