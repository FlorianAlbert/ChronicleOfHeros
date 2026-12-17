# Coding standards

These standards govern new and changed code. They describe the intended design,
not a guarantee that every existing implementation already conforms. Before
designing or changing code, read every relevant section and ADR. Surface
conflicts with an ADR rather than silently overriding it.

## Architecture governance

Key words follow RFC 2119. This section defines the rules authors and reviewers
apply; the
[`architecture-planning` skill](.agents/skills/architecture-planning/SKILL.md)
holds the planning procedure.

### Architecture documentation

- `ARCHITECTURE.md` and its slices under `docs/architecture/` are normative and
  MUST describe the code at every commit. Load `ARCHITECTURE.md`, then only the
  slices its reading guide selects.
- [`docs/architecture/conventions.md`](docs/architecture/conventions.md) defines
  diagram scope and level of detail, slice structure, and verified-view syntax.
  Every slice MUST follow it.
- Code that knowingly departs from an ADR or these standards MUST be listed in
  the affected slice's `## Known deviations` section, naming the ADR or standard
  and linking the tracking issue. The tracking issue need not have an approved
  architecture design.

### Architectural changes

A change is architectural when it would make a statement or diagram in
`ARCHITECTURE.md`, a slice, these standards, or an ADR inaccurate, or when it
adds something `docs/architecture/conventions.md` requires those documents to
show. This explicitly includes changes to:

- projects and project references;
- production NuGet packages (test and analyzer packages are excluded);
- contract interfaces and their operations;
- HTTP endpoints;
- Aspire resources and parameters;
- `DbContext` types, entities, relationships, and migrations;
- cross-layer or cross-capability collaborations;
- state machines;
- key classes documented in a slice.

Any other change takes the fast path: the author states
`Architecture impact: none (checked slices: …)` and proceeds without approval.
If impact appears mid-task, work MUST stop and return to planning.

### Planning and approval

- Architectural exploration belongs in grilling/wayfinding. Spec creation
  synthesizes requirements and settled constraints; a dedicated architecture
  design step follows the spec and precedes ticket creation. Settled decisions
  MUST carry forward rather than trigger repeated interviews. A design that
  exposes a product trade-off returns that specific question to discussion and
  updates the spec explicitly.
- Target architecture lives in the spec issue's `## Architecture design`,
  separate from current-state docs. It references relevant current views and
  assumptions, shows clean target views, and explains changes separately.
  Proposed ADR and standard wording stays in that design until implemented.
  Current-state slices MUST contain neither target drafts nor pending-design
  pointers. Related plans are discovered through the issue tracker.
- A design MUST identify unresolved architectural decisions and remain
  unapproved until they are resolved. Publishing a spec does not make
  unresolved work implementation-ready. An architectural change MUST NOT be
  implemented before an explicit affirmative answer to a yes/no question
  approving its documented design. Record
  `Approved by @<user> on <YYYY-MM-DD>` and the approved scope.
- Architectural tickets MUST reference the approved design and state their
  own contribution, prerequisites, required end state, current-doc updates,
  and verification. The user reviews the breakdown; renewed architecture
  approval is required only for changed target decisions or newly introduced
  intermediate-state decisions. Editing the same slice alone does not impose
  a ticket dependency.
- Before implementing a ticket, recheck relevant assumptions against living
  code and docs. A pinned baseline commit is not required. Unrelated drift
  does not invalidate approval; conflicting assumptions MUST be reconciled
  before implementation, with renewed approval for changed architectural
  decisions. Editorial changes alone do not require renewed approval.
- Small direct tasks may use a compact conversation proposal and approval
  without a spec issue or ticket breakdown. The same separation, decision,
  verification, and approval rules apply.
- Non-interactive agents MUST implement only no-impact work or contributions
  covered by explicit approval. Otherwise they post a Proposed design or
  scoped amendment as an issue/PR comment, apply
  `needs-architecture-approval`, and stop without implementing.
- An approved legacy `## Architecture delta` remains valid for its documented
  scope after revalidating relevant assumptions. New or revised architectural
  decisions use the design format. Migration preserves existing decisions,
  evidence, open questions, and approval status before removing old drafts.

### ADRs

- Every ADR has a status line directly under its H1, in one of these forms:
  - `Status: Accepted`: the decision is in force and built.
  - `Status: Accepted, implementation pending (#N)`: the decision is approved
    but not fully built; `#N` is the issue holding the approved design for the
    unbuilt part. Separate several issues with commas: `(#N, #M)`.
  - `Status: Accepted, under revision (#N)`: the decision governs the current
    code, but `#N` plans its replacement. Agents MUST NOT implement its unbuilt
    parts; the planning in `#N` decides whether it is superseded or amended.
  - `Status: Superseded by ADR-NNNN`.
- ADRs are concise living decision records, edited in place. Every ADR change
  goes through the approval gate; the change that completes a pending
  implementation sets its status to `Accepted`.
- Write a new ADR only for a hard-to-reverse or surprising trade-off. Draft its
  proposed wording in the design; apply it to the ADR with implementation.
  Slice updates are required for every architectural change, with or without
  an ADR.

### Verification

- Verified views MUST match the code. The doc-conformance tests in
  `tests/ChronicleOfHeros.Architecture.Tests` check them; those and the other
  architecture tests MUST pass.
- An architecture test that encodes a documented rule changes in the same
  commit as the slice or standard documenting that rule.

### Review checklist

Reviewers MUST apply every item to the reviewed change. Authors MUST apply it to
their own change before completing it.

1. **Code and slices**: every architectural change in the diff appears in the
   affected slices; no slice statement or diagram became inaccurate.
2. **Approval evidence**: every architectural change traces to an
   `Approved by @<user> on <YYYY-MM-DD>` line, either in its issue's
   `## Architecture design`, its approved ticket transition, or in the commit
   message or PR description, covering exactly the implemented contribution.
   Approved legacy deltas remain acceptable evidence. An unapproved
   architectural change is a blocking finding.
3. **Planning separation**: target designs and proposed ADR/standard wording
   stay in the issue until implemented; current-state slices contain no
   future-state drafts or pending-design pointers. Ticket end states and
   relevant assumptions have been checked against the current code.
4. **Known deviations**: new departures from an ADR or these standards are
   listed under `## Known deviations` with a tracking issue, which may still
   lack an approved design; resolved ones are removed.
5. **ADRs**: status lines match the code; no change builds an unbuilt part of
   an ADR under revision; ADR edits are approved; a new hard-to-reverse or
   surprising trade-off has an ADR.
6. **Verified views and tests**: verified views match the code; the build and
   architecture tests pass.
7. **Clean views**: current and target views each depict one state; no
   added/removed/changed draft overlays remain.
8. **Commit consistency**: in every commit of the change, not only in the
   final diff, the code and the docs describe the same state. A later commit
   that repairs an earlier inconsistent one does not pass.

## Capability architecture

### Contracts and ownership

- Model each independently composable product concern as a capability with
  exactly one public contracts project and one implementation project.
- Contracts contain public interfaces and transport-neutral request and response
  DTOs, organized by public responsibility. Keep cross-boundary operation
  results in their own contract. Do not expose implementations, persistence
  entities, database contexts, framework options, or framework identity types.
- A capability owns its domain concepts and relational data, including its
  context, entities, configurations, and migrations.
- Keep contracts unversioned while all consumers are inside the pre-release
  solution. Introduce versioning when an independently deployed external
  consumer requires it.
- Consumers and transport adapters reference another capability only through
  its contracts. Executable hosts and the implementation's own tests may
  reference the implementation only to call its public registration API.

### Implementation layers

- Keep `Domain`, `Application`, `Infrastructure`, and `DependencyInjection`
  inside the implementation project.
- `Domain` has no framework or other internal-layer dependencies.
  `Application` depends only on `Domain`, public contracts, and private ports
  it owns. `Infrastructure` implements those ports and owns persistence and
  framework integrations. `DependencyInjection` alone assembles the capability.
- Keep implementations and private ports internal. Do not expose internals to
  tests with `InternalsVisibleTo`. Public implementation surface is limited to
  the registration API, narrowly necessary composition configuration types, and
  approved framework-convention types; public behavior belongs in contracts.
- Introduce a shared kernel only for a stable business concept with genuine
  shared ownership, an ADR, and a narrow dependency allowlist. Framework-surface
  exceptions likewise require an ADR and a narrow architecture-test allowlist
  explaining the exception and its allowed consumers.

### Registration and composition

- The host calls exactly one registration method per installed capability.
  The method is named for the implementation it installs,
  `Add<Implementation><Capability>`, not for the provider-neutral contract.
  It takes an `Action<TOptions>` callback only when the implementation needs
  configuration that belongs in code; otherwise it takes no parameters.
- Every service-registration configuration callback calls an explicitly named
  member on its options object. Registration owns configuration binding and
  validation; required invalid configuration fails at startup. Raw configuration
  and the implementation's service graph are not public APIs.
- Hosts are composition and transport adapters: entry points configure the host,
  register capabilities, and compose endpoints rather than own business workflows
  or framework persistence.
- Each HTTP endpoint adapter owns one route-and-method operation, including
  authorization, request binding, and response mapping, and depends on
  capability contracts. Register and map adapters explicitly through dependency
  injection, without reflection scanning.
- When a capability owns relational data, the AppHost declares its migrations
  with `Aspire.Hosting.EntityFrameworkCore` (`AddEFMigrations`), not with a
  dedicated migrations host or a registration option. Host application code
  never runs migrations.
- Project-reference changes are [architectural changes](#architectural-changes);
  the architecture tests' reference rules change with them.

### Persistence

- Use PostgreSQL with EF Core and Npgsql for capability-owned relational data.
  Registration uses Aspire's PostgreSQL integration for service discovery and
  PostgreSQL-aware health checks.
- Every concrete `DbContext` overrides `OnModelCreating` and explicitly applies
  every entity configuration it owns. Put each mapping in a separate
  `IEntityTypeConfiguration<TEntity>` and apply known configurations directly,
  without assembly scanning.

See [ADR 0002](docs/adr/0002-postgresql-as-the-datastore.md) and
[ADR 0007](docs/adr/0007-contract-first-capability-architecture.md).

## C# style

- Follow the repository's [`.editorconfig`](.editorconfig) for formatting and
  style settings.
- Write LINQ with fluent method chains such as `.Where(...).Select(...)`, rather
  than C# query-expression syntax.
- Extension containers represent adapter behavior and use the `Extensions`
  suffix; runtime services do not use that suffix. Declare extension methods
  and members with C# 14+ `extension(...)` blocks, not legacy `this` parameters.
- Prefer MSBuild properties or items to source assembly attributes for assembly
  metadata or visibility configuration.

## Web and security boundaries

- Orchestrate the distributed application with Aspire and use shared service
  defaults for telemetry, resilience, and health configuration.
- Render Blazor statically by default. A component that needs Blazor
  interactivity opts into `InteractiveServer`.
- All HTTP traffic, browser-facing and service-to-service, MUST use HTTPS.
  Hosts MUST NOT expose plain-HTTP endpoints, and service-discovery URIs use
  `https://` only, never `https+http://`. Transport security for non-HTTP
  protocols, such as PostgreSQL TLS, belongs to the deferred deployment-topology
  decision.
- The Web host is the sole browser-facing origin. Any Web-to-API calls MUST be
  server-to-server; Web MUST NOT expose a browser route that forwards to the API.
- The API validates Keycloak bearer tokens but currently has no application
  authorization policies or application endpoints. Browser mutations require
  antiforgery validation. Keycloak owns accounts and authentication under
  [ADR 0006](docs/adr/0006-identity-backed-jwt-authentication.md). Web establishes
  browser sessions through OIDC using the ASP.NET Core protected authentication
  cookie, including saved OIDC tokens, as described in
  [ADR 0004](docs/adr/0004-same-origin-web-api-gateway.md).
  Operator-mediated creation uses the account-management capability from Web;
  administrative client credentials stay server-side, separate from browser OIDC.

See also [ADR 0001](docs/adr/0001-aspire-orchestrated-distributed-architecture.md)
and [ADR 0003](docs/adr/0003-blazor-static-rendering-with-interactive-server.md).

## Localization

- Localize application-owned visible Web text, page titles, and accessibility
  labels. Each page or reusable component owns resources beside its
  implementation; reserve shared resources for genuinely cross-cutting
  vocabulary.
- The neutral resource is English (`en-US`) and is the canonical key set. Every
  other supported display language has a concrete-locale resource with the same
  keys; choose descriptive keys for the owning component's meaning. Use
  `IStringLocalizer<TComponent>` for component resources and the shared-resource
  localizer only for shared vocabulary.
- Missing localized values fall back to English; if the English key is also
  missing, display the key and record a warning. Treat either omission as a
  translation defect. Test fallback with test-only incomplete resources, keeping
  production resources complete.
- When adding a display language, register its concrete locale and formatting
  culture, provide matching resources, expose its self-name in the selector,
  and ensure the resource-parity tests cover it. Add browser and selector
  coverage for the new language.
- German copy uses informal singular `du` and official German Dungeons & Dragons
  5e terminology where available. Keep English proper names only when there is
  no official German term.
- Display culture affects formatting, not Dungeons & Dragons rules units or
  calculations. Run resource-parity tests and cover relevant browser-visible
  behavior when changing translations or supported languages.

See [GLOSSARY.md](GLOSSARY.md) for display-language behavior and
[ADR 0005](docs/adr/0005-localization-architecture.md) for the localization
architecture decision.

## Web UI style

- Web pages and components MUST follow the [UI style guide](docs/ui-style-guide.md):
  take colours, fonts, radii and shadows from the custom properties in
  `src/ChronicleOfHeros.Web/wwwroot/app.css`, and reuse its shared component
  classes before writing page-specific styles.
- Component-scoped CSS covers layout and page-specific details only; it MUST NOT
  hard-code a colour or font a token covers or restyle a shared component.
  Extend `app.css` and the guide instead.
- Every concrete `ModalDialog<TResult>` MUST expose a strongly typed static
  `ShowAsync(ModalDialogManager dialogs, ...)` that owns its parameter dictionary
  and frame CSS class. Production code MUST open dialogs through that method and
  MUST NOT call `ModalDialogManager.ShowAsync<TDialog, TResult>` directly; see the
  [UI style guide](docs/ui-style-guide.md#reusable-razor-components).
- `App.razor` MUST keep the modal outlet static. An interactive caller's
  circuit-scoped `ModalDialogManager` MUST dynamically mount `ModalDialogHost`
  into that outlet as a JavaScript root component in the caller's existing
  InteractiveServer circuit; `App.razor` and `MainLayout` MUST remain static.
  Static-only pages MUST NOT start a circuit or mount a host. The host MUST stay
  outside caller markup so page custom properties and `::deep` rules cannot
  reach dialog content. The manager MUST remove the host after completion or
  cancellation, and dialog callers MUST cancel pending requests when disposed.
- Pages written before the guide adopt it when they are next substantially
  changed.

## Tests and verification

- Test capability behavior through public contracts and registration: resolve
  public contract interfaces and assert observable results using contract DTOs.
- Test relational behavior against PostgreSQL in Testcontainers. Apply the
  capability's migrations before exercising its runtime registration; the first
  capability that owns relational data decides how tests apply them. PGLite, EF Core InMemory, SQLite, mocked
  databases, and mocked internal collaborators are not substitutes.
- Use distributed-application tests for cross-host behavior such as Web-to-API,
  health, and authentication flows, retaining the owned collaborators. Test
  browser-visible behavior with C# Playwright or an Aspire integration test
  rather than mocking a component's own services. Use xUnit v3 for .NET tests
  and `Aspire.Hosting.Testing` for distributed-application tests.
- Test projects live under `tests/` and inherit the Microsoft.Testing.Platform
  runner settings, xUnit v3, code coverage, and the global `Xunit` using from
  `tests/Directory.Build.props`. Their project files declare only
  project-specific packages and references.
- Architecture tests are build-breaking and cover reference direction, internal
  layers, public surfaces, composition roots, and endpoint rules; review is
  still responsible for cohesion and single-responsibility judgment.
- Before completing any code change, inspect every changed capability boundary,
  composition path, persistence model, database test, and C# extension
  declaration against the applicable standards; the
  [review checklist](#review-checklist) covers the architecture documents.
- Validate changed .NET projects with a build and the smallest relevant test
  selection; expand validation when the change or results require it. Tests
  run on Microsoft.Testing.Platform (see `global.json`), so select a test
  project with `--project`, for example
  `dotnet test --project tests/ChronicleOfHeros.Architecture.Tests/ChronicleOfHeros.Architecture.Tests.csproj`.
  The AppHost test project needs Docker. When a running app locks
  build outputs, add `--artifacts-path artifacts` (git-ignored; it must stay
  inside the repository because the architecture tests locate the repository
  root from their output directory).
- Continuous integration (`.github/workflows/ci.yml`) builds the solution and
  runs every test project on each pull request to and push to `main`. Its
  `build-and-test` check MUST pass before merging. Coverage is reported but not
  gated.
