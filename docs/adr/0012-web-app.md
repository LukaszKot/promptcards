# ADR-0012: Web app tooling, API contract, sign-in and PWA shell

**Date**: 2026-12-28
**Status**: accepted
**Deciders**: Łukasz Kot (with Claude Code)
**Jira**: PA-226

## Context

Spec §8.3 asks for a React and TypeScript web app built with Vite, installable as a PWA. The registration `promptcards-web` exists (ADR-0009). Still open are the component library, how the client stays in step with the API, how tokens are renewed, and how a cached app gets updated.

Tempo answered most of the tooling questions in its ADR-0007 and ADR-0008. This decision follows them where PromptCards has no reason to differ.

## Decision

### Tooling

- The app is in `web/`: Vite, React, TypeScript, React Router and npm. oxlint and Prettier run in CI.
- **Material UI** is the component library, as in Tempo and Meal Math. The theme is in `web/src/theme.ts`.
- **Theme:** system, light and dark come from MUI's colour schemes. The choice is kept in `localStorage`, per device.
- **Layout:** a sidebar on wide screens and a menu drawer on narrow ones, because the seven sections don't fit a bottom bar.
- **Tests:** Vitest with Testing Library, and a Playwright smoke test that answers the Entra and API requests itself (ADR-0006, amended).

### Routes

| Screen | Path |
|---|---|
| Decks | `/decks`, and `/` redirects there |
| Deck overview, Deck options *(amendment proposed by PA-236)* | `/decks/:deckId`, `/decks/:deckId/options` |
| Preset *(amendment proposed by PA-236)* | `/presets/:presetId` |
| Study | `/decks/:deckId/study` |
| Add, Edit | `/cards/new`, `/cards/:cardId/edit` |
| Browse, Stats, Activity, Trash, Settings | `/browse`, `/stats`, `/activity`, `/trash`, `/settings` |

### The API contract

- The API serves its OpenAPI document at `/openapi/v1.json`, without authentication. The repo is public, so the document reveals nothing new.
- It's OpenAPI 3.1, set explicitly, because .NET 11 defaults to 3.2.
- JSON numbers are strict. ASP.NET Core otherwise accepts numbers sent as strings and types every integer as `integer | string`.
- The document is committed as `openapi/v1.json`, for the web and iOS clients. An integration test fails when it differs from what the API image serves.
- `openapi-typescript` generates `web/src/api/schema.d.ts` from it, and `openapi-fetch` is the runtime client. The web workflow generates the file again and fails if it changes.
- The generator has its own package, `web/codegen`, with TypeScript 5. It uses the compiler's JavaScript API, which TypeScript 7 no longer has.

### Server data *(amendment proposed by PA-236)*

- **TanStack Query** loads and caches API data, as in Meal Math. Several screens show the same decks and presets, and a write has to refresh all of them.
- Each signed-in account has its own cache, in memory only.
- Failed reads are retried up to three times, except when the API refused them (4xx) or the user has to sign in. Writes aren't retried.

### Sign-in

- MSAL signs in by redirect only.
- Access tokens are renewed with the refresh token (`CacheLookupPolicy.AccessTokenAndRefreshToken`), never in a hidden iframe. In MSAL 5 an iframe needs a second registered redirect page.
- The redirect is handled before the app renders, and the account that signed in last is the one used.
- Tokens stay in `sessionStorage`, MSAL's default, so each tab has its own session.
- When the refresh token has expired, or the API answers 401, the app shows the sign-in page.

### PWA

- `vite-plugin-pwa` generates the manifest and a service worker that precaches the app shell. API responses aren't cached. Offline study is PA-252.
- A new version waits until the user chooses to reload, so it doesn't interrupt an edit or a review in that tab.

## Alternatives Considered

### Alternative 1: Generate the document during the .NET build
- **Pros**: No running API needed.
- **Cons**: The API's start-up code runs in every build, including the image build.
- **Why not**: The integration tests already run the image that ships, so they compare the real thing.

### Alternative 2: `@hey-api/openapi-ts`
- **Pros**: Generates a function per endpoint.
- **Cons**: More generated code. The published version needs the same compiler API.
- **Why not**: It doesn't remove the TypeScript 5 dependency, and typed paths are enough.

### Alternative 3: TypeScript 5 for the whole app
- **Pros**: One package.
- **Cons**: Holds the app back for a build-time tool, and differs from the sibling apps.
- **Why not**: A separate package keeps the old version in one place.

### Alternative 4: Update the app automatically
- **Pros**: Nobody runs an old version for long.
- **Cons**: The page reloads by itself and loses unsaved input.
- **Why not**: Losing a half-written card is worse than a visible "Reload" message.

## Consequences

### Positive
- An API change that isn't carried to the clients fails CI.
- Later web tickets fill in existing routes.

### Negative
- Changing the API takes two extra steps: updating `openapi/v1.json` and generating the types.
- The user signs in again in every new tab, each time the installed app is opened, and about once a day in a tab that stays open. While the Entra session lasts, that usually needs no password.
- Signing in needs a connection, so opening the installed app offline shows only the sign-in page. PA-252 has to solve this for offline study.
- Material UI makes up most of the bundle.

### Risks
- **Reloading for a new version reloads every open tab** that shows the message, so unsaved input in another tab is lost. The editor (PA-240) has to guard against that.
- **An old app can call a newer API** until its user reloads, so API changes must stay compatible for a while.
