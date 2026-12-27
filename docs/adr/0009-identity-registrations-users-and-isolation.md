# ADR-0009: App registrations, users and `UserId` isolation

**Date**: 2026-12-27
**Status**: accepted
**Deciders**: Łukasz Kot (with Claude Code)
**Jira**: PA-221

## Context

PromptCards is multi-user, and each user's data is isolated (spec §1). Clients sign in through platform's shared Entra External ID tenant (platform ADR-0002). This ADR decides:

- how PromptCards is registered in that tenant, and who can sign in
- how the API validates tokens
- how a user record comes into being on the first sign-in, and which key it has
- how one user is kept from reaching another user's data

Tempo solved the same problems in its ADR-0009 (registrations) and ADR-0012 (accounts and isolation). This decision follows them, and the differences are listed below.

## Decision

### Registrations are Terraform in `infra/main`

`identity.tf` holds three applications, their service principals and the user flow. The `azuread` and `msgraph` providers sign in to the External ID tenant with OIDC as `promptcards-github-actions-identity`. Platform's bootstrap creates that identity (platform ADR-0008, PA-547), because this repo's Terraform can't create the identity it signs in with.

| App | Type | Redirect URIs | Notes |
| --- | --- | --- | --- |
| `promptcards-api` | Web API | none | Scope `access_as_user`, identifier URI `api://<client-id>` |
| `promptcards-web` | SPA | the Static Web App's origin, `http://localhost:5173/` | Pre-authorised for the API scope |
| `promptcards-ios` | Public client | `msauth.com.lukaszkot.promptcards://auth` | Pre-authorised for the API scope |

- All three use v2 access tokens.
- External ID users can't consent to apps themselves, so Terraform grants Graph `openid` and `offline_access` for all users.
- The user flow `promptcards` offers email with password, and Apple. Sign-up is off (`isSignUpAllowed = false`), so the owner lets each person in (`infra/README.md`).
- The Apple provider belongs to the whole tenant and is configured by hand (PA-175). Only its ID is used here.
- The applications and the flow have `prevent_destroy`.

### The API validates tokens itself

- The API uses `Microsoft.AspNetCore.Authentication.JwtBearer`, configured from the `Authentication` section. `Authority` is `https://<tenant name>.ciamlogin.com/<tenant id>/v2.0`, and `Audience` is `promptcards-api`'s client ID.
- Every `/api/*` route needs an authenticated user with the `access_as_user` scope. The answer is 401 without a valid token and 403 without the scope. `/health` is anonymous.
- CORS allows the Static Web App's origin and `http://localhost:5173`.

### Users are keyed on the Entra object id

- A new Identity module (ADR-0002) owns `User` in the schema `identity`. `User.Id` is the token's `oid`, and it's the `UserId` on every user-owned row. There's no separate `EntraObjectId` column.
- `oid` is used, never `sub`. For Apple users, `sub` follows the Apple identity rather than the Entra user.
- `User` also holds `DisplayName` (nullable, from the token's `name` when the user is created), `TimeZone` (an IANA name, default `UTC`) and `DayStartHour` (default 4).
- `GET /api/me` returns the user. `PATCH /api/me` changes the time zone, and returns 400 for a name that isn't a known IANA zone. Clients can set the device's zone after the first sign-in.

### Provisioning

`/api/*` endpoints are ASP.NET Core controllers, all mapped with the authorization policy. `UserFilter`, a global MVC action filter, runs on every one of them after authorization:

1. It sets `UserContext` from the validated token's `oid`. A route, query string or body never sets the user.
2. It adds the user if they don't exist. The user row and its outbox row commit together (ADR-0008).
3. If a concurrent first request won the race, the duplicate key counts as success.

`User.Create` raises `UserCreated`, which becomes the integration event `identity.user-created`. Learning handles it by adding a "Default" preset and a "Default" deck. It does nothing if the user already has a preset, on top of the inbox check.

### Query filters

- Every module's DbContext takes `UserContext` and puts a named filter, `"User"`, on every user-owned entity. `User` is filtered on its own `Id`. A query that runs without a user throws.
- Soft-deleted decks have a second named filter, `"SoftDelete"`.
- New rows take their `UserId` from `UserContext`, never from input. Updates and deletes load the row first or use `ExecuteUpdate`/`ExecuteDelete`, and the filter applies to both.
- A model test requires the `"User"` filter on every entity except outbox and inbox rows.
- `IgnoreQueryFilters()` isn't used. Anything that needs to cross users, such as the nightly purge (PA-237), needs its own decision.

### Configuration and public logs

The tenant ID, authority, CI client ID and Apple provider ID come from GitHub Secrets, so they're masked in this repo's public logs.

Terraform prints resource IDs, so the registrations' client IDs and object IDs can appear in its logs. This is accepted: they aren't secrets, and the web and iOS apps ship their client IDs anyway. The matching outputs are still marked sensitive.

### Differences from Tempo

| Area | Tempo | PromptCards | Why |
| --- | --- | --- | --- |
| Email | Stored, from an optional claim | Not stored | Spec §2 doesn't list it |
| Request handling | Controllers call commands through Mediator | Controllers call a plain service | Nothing here needs more |
| Time zone | Not on the account | On the user, changeable from the first day | Study days depend on it (spec §5.1) |
| CI identity in the tenant | Created by hand | Created by platform's bootstrap | Its permissions are reviewed as code |
| Client ID outputs | Not sensitive | Sensitive | Identifiers are Secrets in this repo |

## Alternatives Considered

### Alternative 1: A separate `User.Id` with a unique `EntraObjectId`
- **Pros**: Rows don't depend on the tenant.
- **Cons**: Every request needs an unfiltered lookup from `oid` to `User.Id`, and the loser of a first-sign-in race has to load the winner's row.
- **Why not**: The owner chose the simpler key, the same as Tempo's.

### Alternative 2: The client sends its time zone with the first request
- **Pros**: The zone is right from the start.
- **Cons**: Every client has to send it on every request, because any of them can be the first. It still can't be changed later.
- **Why not**: The owner chose a default and an endpoint to change it.

### Alternative 3: Create the defaults in the same request
- **Pros**: They exist as soon as the first request returns.
- **Cons**: Identity would write Learning's data or call it directly.
- **Why not**: ADR-0007 decided that modules react to each other through events.

### Alternative 4: `Where(x => x.UserId == …)` in each query
- **Pros**: Explicit.
- **Cons**: Easy to forget, and forgetting it leaks data.
- **Why not**: The filter and its model test make isolation structural.

## Consequences

### Positive
- Registrations are reviewed in PRs, and the API trusts only tokens issued for it.
- A new entity without the filter fails a test.

### Negative
- The Default deck and preset appear shortly after the first sign-in, not within it: usually within moments, and up to about 30 seconds plus a cold start. Clients must tolerate their absence.
- Every `/api/*` request does one primary-key lookup, so it wakes the database.
- Letting in an Apple user means opening sign-up briefly.

### Risks
- **Replacing the tenant** would give every user a new `oid`, so every `UserId` would have to be migrated.
- **Until a client sets the time zone**, study days start at 04:00 UTC.
- **`msgraph` is pre-1.0.** It's used for three generic resources, so a breaking change is contained.
