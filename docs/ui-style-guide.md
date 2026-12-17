# UI style guide

This guide describes ChronicleOfHeros' visual house style. It blends the
original "paper & ink" look with rounded, softly raised surfaces. The tokens
and shared components live in
[`src/ChronicleOfHeros.Web/wwwroot/app.css`](../src/ChronicleOfHeros.Web/wwwroot/app.css),
which every page loads. [CODING_STANDARDS.md](../CODING_STANDARDS.md#web-ui-style)
makes the guide binding for new and changed Web UI.

## How to style a page

1. Wrap the page in `.page`. Use `.page-header` with `.page-title` and an
   optional `.page-subtitle` for the heading row.
2. Build the content from the [shared components](#components).
3. Put only layout in the component's scoped `.razor.css`: grids, widths,
   spacing between your own blocks, and sticky positioning. Read every colour,
   font, radius and shadow from a token such as `var(--ink)`, never a literal.
4. If a page needs a look the components don't cover, add a token or component
   to `app.css` and document it here, rather than styling it locally.

## Tokens

### Colour

| Token | Meaning |
|---|---|
| `--page` | Page background (off-white paper). |
| `--paper` | Raised surfaces: cards, panels, inputs. |
| `--ink` / `--ink-hover` | Text, primary buttons, the selected outline. |
| `--muted` | Secondary text, section labels, disabled names. |
| `--line` / `--line-soft` | Borders and dividers. |
| `--accent` (+ `-strong`, `-soft`, `-faint`, `-tint`, `-line`) | The red signal colour. Used **only** for destructive actions, errors, the danger zone, focus rings, the selection marker and the Operator badge. |
| `--ok` / `--ok-soft` | "On": enabled accounts, active toggles, success notices. |
| `--off` / `--off-soft` | "Off": disabled accounts, inactive toggles. |
| `--warn` (+ `-soft`, `-line`) | Something needs attention but isn't wrong, e.g. a pending setup. |
| `--info` (+ `-soft`, `-line`) | Neutral categories, e.g. the Player badge. |
| `--parchment` / `--parchment-line` | Avatars. |

Each colour keeps one meaning. Green never marks a selection, and red never
means "on".

### Type

| Token | Use |
|---|---|
| `--font-display` (Georgia) | Page titles and names of people or things. |
| `--font-body` (Trebuchet MS) | Body text, buttons, form input. |
| `--font-label` (Courier New) | Small uppercase labels, column headings, badges, credentials and codes. |

### Shape and depth

- `--radius` for cards and panels, `--radius-small` for buttons, notices and
  the danger zone, `--radius-pill` for badges, chips and switches.
- `--shadow` at rest, `--shadow-hover` on hover, `--shadow-raised` for the
  selected item. Shadows are soft and ink-tinted, never hard offsets.

## Components

| Class | Use |
|---|---|
| `.page`, `.page-header`, `.page-title`, `.page-subtitle` | Page frame and heading row. |
| `.section-label` | Uppercase heading for a group inside a panel or list. |
| `.hint` | Short muted explanation, e.g. why a control is disabled. |
| `.visually-hidden` | Text for screen readers only. |
| `.btn` + `.btn-primary` | The single main action in a view (Save, Create). Dark ink. |
| `.btn` + `.btn-secondary` | Secondary actions such as Cancel or Retry. |
| `.btn-icon` | Compact padding for an icon-only button; give the button an accessible name. |
| `.btn` + `.btn-danger-outline` | Starts a destructive action. Only inside a `.danger-zone`. |
| `.btn` + `.btn-danger` | Confirms a destructive action after a confirmation prompt. |
| `.btn-block` | Full-width button, e.g. in a side panel. |
| `.button-row` | Groups buttons that sit side by side. Wraps with a gap, so longer translations still fit. |
| `.card` (+ `.card-interactive`, `.selected`) | A separated list item. Interactive cards are buttons; the selected one gets an ink border and a red marker on the left. |
| `.panel`, `.panel-section` | An editing or detail surface, with sections divided by soft lines. A section that opens the panel has no line above it. |
| `.danger-zone` | A red-bordered area that holds destructive actions apart from Save. |
| `.confirmation-dialog` | A native modal `dialog` for confirming a destructive action. Open with `showModal()` to make the background inert; focus Cancel initially and support Escape to cancel. |
| `.modal-dialog` | Neutral styling for a native modal `dialog` that is not a destructive confirmation. |
| `.dialog-title` | Display-font heading for a dialog with grouped content. |
| `.credential-text` | Monospace type for credential values that are read or copied verbatim. |
| `.user-name` | Display-font account name in cards and the account editor. |
| `.notice` + `.notice-ok` / `.notice-error` | Result messages after an action. |
| `.status-dot` + `.status-dot-on` / `.status-dot-off` | Compact on/off state. Always pair it with `.visually-hidden` text or a `title`. |
| `.avatar` (+ `.avatar-off`) | Initial of a person or entity. |
| `.badge` + `.badge-accent` / `.badge-info` / `.badge-warn` / `.badge-ink` | Short labels. Show a badge only when it carries information (e.g. "Setup pending" only while pending). `.badge-ink` marks the current user ("You"). |
| `.chip-group`, `.chip` | Toggle pills for picking any number of options, e.g. roles. Wrap a checkbox in the `.chip` label. |
| `.switch`, `.switch-track` | A single on/off setting, e.g. account access. Use `role="switch"` on the checkbox. |

## Interaction rules

- One `.btn-primary` per view. Keep destructive actions in a `.danger-zone`,
  away from the primary action, behind a confirmation step.
- Don't make every list item expandable with an arrow. Select a card and edit
  it in a side `.panel`.
- Show state compactly (dots, badges) instead of full sentences in list rows.
- Disable controls the current user must not use and explain why in a `.hint`.

## Reusable Razor components

- Modal dialogs are opened from C#, never declared in markup at the call site:
  1. `App.razor` provides a static, persistent modal outlet. An interactive
     caller's circuit-scoped `ModalDialogManager` mounts `ModalDialogHost` into
     that outlet on demand as a JavaScript root component in the caller's
     existing InteractiveServer circuit. `App.razor` and `MainLayout` remain
     static (ADR 0003); static-only pages neither start a circuit nor mount a
     host. The host is outside caller markup, so page custom-property overrides
     and `::deep` rules don't reach dialog content. The manager removes the host
     after completion or cancellation, and the browser script also removes it
     when circuit reconnection begins.
  2. Inject `ModalDialogManager` and `await` the concrete dialog's static, strongly
     typed `ShowAsync`, passing the manager and the dialog's values, for example
     `ConfirmationDialog.ShowAsync(ModalDialogs, title, description, confirmText, onConfirm)`.
     Callers MUST NOT call `ModalDialogManager.ShowAsync<TDialog, TResult>` or
     build dialog parameter dictionaries themselves; only the manager's own tests
     may. The returned `ModalDialogResult<TResult>` reports `IsCancelled` or the
     dialog's `Value`. Pass a token tied to the caller's lifetime; dispose of the
     token source with the page so navigation cancels pending dialog requests and
     removes their content. Only one dialog may be open per circuit; an overlapping
     request throws.
  3. A new dialog type inherits `ModalDialog<TResult>`, renders its title and
     description using the inherited `TitleId`/`DescriptionId`, and finishes with
     `CompleteAsync(value)` or `CancelAsync()`. It MUST expose
     `internal static Task<ModalDialogResult<TResult>> ShowAsync(ModalDialogManager dialogs, ...)`
     with one typed argument per parameter it needs. That method passes the values
     to `dialogs.ShowAsync<TDialog, TResult>(parameters, cssClass)`, keyed by
     `nameof(...)`, and selects the dialog's frame class, such as
     `"confirmation-dialog"`. Content and behavior belong in the dialog, not in the
     manager, host, or caller. See `ConfirmationDialog`/`OneTimeCredentialDialog`
     and their callers in `Pages/Users.razor` `ConfirmAsync`.
- `Components/Shared/ModalDialogFrame` owns native modality and its JavaScript
  lifecycle. The host keeps the frame mounted and supplies accessible label and
  description IDs, content, styling, open state, and cancellation handling.
- `Components/Shared/ConfirmationDialog` is one concrete modal implementation.
  Supply localized title, description, action text, and callbacks; busy operations
  disable both actions and block Escape cancellation. The manager generates unique
  accessibility IDs for each request.
- `Components/Shared/OneTimeCredentialDialog` displays a success notice, username,
  temporary password, and localized one-time delivery warnings. Each value has an
  accessible copy button with status feedback. Done and Escape dismiss the dialog;
  callers own subsequent navigation. Keep `data-one-time-credentials` for history
  cleanup and the `data-temporary-password` and `data-credential-username` hooks
  for copying and browser tests.
- `Components/Accounts/UserList` and `UserAccountEditor` provide the account card
  list and settings editor. They use shared visuals; their scoped CSS owns layout.
  The page owns selection, drafts, authorization, and mutations.

## Scope

The Users page is the reference implementation. Pages written before this guide
(Home, Create user, Not found, Error, Access denied, the navigation and the
reconnect modal) still use page-local values. They adopt the guide when they are
next substantially changed.

The Keycloak login theme in
`src/ChronicleOfHeros.AppHost/Keycloak/themes/chronicleofheros/login/resources/css/chronicle.css`
can't load `app.css`. Mirror token changes there by hand.
Its language selector uses the same paper, ink, border and focus colours.
Keycloak's built-in click and keyboard handler controls the menu; hovering
highlights controls without opening it. Keep the selector inside the card above
the heading at desktop and mobile widths.
