# Cross-cutting: localization

Scope: how the Web host selects the display language and resolves localized text.
Load when: changing supported display languages, culture selection, the display-language selector or cookie, or resource files and fallback.
Parent: [ARCHITECTURE.md](../../../ARCHITECTURE.md) · Neighbours: [security.md](security.md), [observability.md](observability.md), [../hosts/web.md](../hosts/web.md)

Web owns application localization. The API exposes no application responses. Account
creation maps transport-neutral status values to localized page-owned messages;
it never displays raw Keycloak errors. Terms such as display language follow
[GLOSSARY.md](../../../GLOSSARY.md).

## Culture selection

```mermaid
flowchart TD
    request["Request"] --> cookie{"Cookie ChronicleOfHeros.DisplayLanguage<br/>names a supported culture?"}
    cookie -->|"yes"| chosen["Use it"]
    cookie -->|"no"| accept{"Accept-Language entry, by quality,<br/>skipping q=0 and *, matches<br/>a supported culture exactly or by language?"}
    accept -->|"yes"| chosen
    accept -->|"no"| fallback["Default en-US"]
```

- Supported cultures, used for both culture and UI culture: `en-US` (default) and `de-DE`, declared once in Web `Program.cs`.
- `RequestLocalizationOptions.ConfigureDisplayLanguages` replaces the default providers with `DisplayLanguageRequestCultureProvider` only, so query strings and the ASP.NET Core culture cookie are ignored. `ApplyCurrentCultureToResponseHeaders` adds `Content-Language`.
- A language match picks the first supported culture with the same two-letter language, e.g. `de-AT` → `de-DE`, `en-GB` → `en-US`.
- `App.razor` writes the two-letter UI language into `<html lang>`.

## Keycloak sign-in

Web sends the resolved two-letter UI language (`en` or `de`) as the OpenID
Connect `ui_locales` hint on sign-in. The realm supports both languages, with
English as its fallback. Keycloak renders its own translations and retains its
locale precedence: an explicit choice in Keycloak or a saved Keycloak profile
language can override the hint. Direct visits to Keycloak do not receive Web's
hint.

## Display-language selector

`DisplayLanguageSelector` renders a form with a `returnUrl` and a `locale` select that submits on change to `POST /display-language` ([../hosts/web.md](../hosts/web.md)). The endpoint:

1. Binds `locale` and `returnUrl` from the form; a request failing ASP.NET Core's automatic CSRF check (for example `Sec-Fetch-Site: cross-site`) is rejected with 400.
2. When `locale` matches a supported culture (case-insensitive), sets cookie `ChronicleOfHeros.DisplayLanguage`: 400 days (`Expires` and `Max-Age`), `HttpOnly`, `Secure`, `SameSite=Lax`, `Path=/`. An unsupported value sets nothing.
3. Redirects with 302 to `returnUrl` if it is a safe local path (relative; after repeated URL-decoding it starts with a single `/` and contains no `\`), else to `/`.

## Resources

- Each page and layout component owns `<Component>.resx` (neutral, English, the canonical key set) and `<Component>.de-DE.resx` beside it, and injects `IStringLocalizer<Component>`.
- `Localization/SharedResources` (`.resx`, `.de-DE.resx`) holds shared vocabulary; today only the language names English and German.
- `MissingTranslationDiagnosticStringLocalizerFactory` replaces `IStringLocalizerFactory`. It wraps the ResourceManager factory: a missing localized value falls back to the English resource; a key missing from English renders the key and logs the warning "Translation key {TranslationKey} is missing from its canonical English resource."
- `SharedResources` and the factory are public only for `TranslationResourceTests` in `ChronicleOfHeros.AppHost.Tests`, which check key parity with English, English fallback, and the missing-key warning.
