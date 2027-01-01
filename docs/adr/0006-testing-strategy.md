# ADR-0006: Testing strategy: domain unit tests, architecture tests, one integration tests project, UI tests, E2E

**Date**: 2026-12-27
**Status**: accepted
**Deciders**: Łukasz Kot (with Claude Code)
**Jira**: PA-265

## Context

PromptCards is a modular monolith (ADR-0002) with a React web app and a native iPhone app. It ships as two images: the API, and Jobs, which also runs the migrations (ADR-0001). TaskHive settled the same question in its [ADR-0005](https://github.com/LukaszKot/taskhive/blob/main/docs/adr/0005-testing-strategy.md), and the two apps should test the same way.

What exists today, all under `tests/`:

- `PromptCards.Architecture.Tests` checks module boundaries with NetArchTest.
- `PromptCards.IntegrationTests` starts SQL Server, the Service Bus emulator and a mock token issuer in Docker. It runs `migrate` from the Jobs image, starts the API image and calls it over HTTP. It also tests user isolation, the outbox and the inbox by calling module services against the same kind of database.
- `PromptCards.Scheduling.Tests` and `PromptCards.Messaging.Tests` test the building blocks in memory.
- `PromptCards.Api.Tests` hosts the API in process with `WebApplicationFactory`. It covers health, token validation, CORS, the rule that every endpoint requires authorization, and `UnitOfWorkBehavior`.

No module has unit tests yet, and neither the web app nor the iOS app exists.

In-process API tests run the API's code, not the image that ships. They miss anything the Dockerfile, the image's runtime or its configuration gets wrong.

## Decision

There are five layers. Each has one place in the repo and one job.

### 1. Unit tests

- **One project per module**, next to the module's other projects: `src/Modules/<Module>/PromptCards.<Module>.UnitTests`.
- Each one tests that module's Domain only, entirely in memory: no database, no host, no Docker.
- The first ticket that adds domain logic to a module creates its project.
- **Shared code follows the same placement**, also in memory:
  - `PromptCards.Scheduling.UnitTests`, including the FSRS conformance vectors (ADR-0005)
  - `PromptCards.Messaging.UnitTests`
  - `PromptCards.Api.UnitTests`, for the host's own pipeline code such as `UnitOfWorkBehavior`
- `.dockerignore` keeps `*.UnitTests` projects out of the images' build context.

### 2. Architecture tests

- `tests/PromptCards.Architecture.Tests` checks the boundaries between modules and layers.
- Every new module project is referenced from it, because it sees only the projects it references (ADR-0002).

### 3. Integration tests

`tests/PromptCards.IntegrationTests` is the only integration tests project. It covers the API end to end and cross-cutting concerns:

- **Migrations:** the Jobs image runs `migrate` against SQL Server in Docker before the API starts, as `caj-promptcards-migrate` does in Azure.
- **API:** it runs as its image, built from `src/Hosts/PromptCards.Api/Dockerfile`. Tests make real HTTP calls, so each request goes through the services to a real database. The API is never hosted in process.
- **Cross-cutting module code:** tests of user isolation, the outbox and the inbox may call module services directly, but always against real SQL Server.

Testcontainers starts and stops everything, so `dotnet test` needs only Docker.

**Pending model changes** need no test of their own. Since EF Core 9, `MigrateAsync` throws when a model has changes without a migration, so `migrate` fails and every test that depends on it fails too. No module may suppress `PendingModelChangesWarning`.

### 4. UI tests

- They use only each platform's own test libraries, and don't talk to a real backend.
- **Web:** Vitest with Testing Library. A small Playwright smoke test also runs against the built app and answers the Entra and API requests itself, because sign-in redirects and the service worker need a real browser. *(Amended by PA-226.)*
- **Card snapshots** *(amended by PA-235)*: Playwright opens the standalone card renderer (ADR-0004) from a local file and compares screenshots of the server's golden HTML, in light and dark, in Chromium and WebKit. WebKit stands in for the iOS `WKWebView`. They run in Playwright's Docker image, because each system draws fonts differently.
- **iOS:** Swift Testing or XCTest for the SwiftUI views.

### 5. E2E tests

Everything runs end to end, the way a user sees it:

- **Web:** Playwright against the full stack in Docker (SQL Server, `migrate`, the API image) and the built web app.
- **How the web tests run** *(amendment proposed by PA-554)*:
  - They're in `web/full-stack`. Testcontainers for Node starts the same containers as `PromptCards.IntegrationTests`, including the Service Bus emulator and Azurite, so they need only Docker.
  - Playwright answers the Entra requests, as in the smoke test, but the access token comes from `mock-oauth2-server`. The API validates its signature, issuer, audience and scope. A real redirect to the mock was rejected: MSAL accepts only `https` authorities and asks `login.microsoftonline.com` about unknown hosts, so it would need certificates and a fake answer anyway.
  - Each test signs in as a new user, so tests share one stack without sharing data.
- **iOS:** XCUITest in the simulator.

### What happens to `PromptCards.Api.Tests`

It's folded into the other layers and deleted, together with `Microsoft.AspNetCore.Mvc.Testing`:

| Test now | Goes to |
|---|---|
| Health, rejected tokens (401), missing scope (403), CORS | `PromptCards.IntegrationTests`, over HTTP against the API container |
| Every endpoint except health requires authorization | `PromptCards.Architecture.Tests`: no controller or action has `[AllowAnonymous]`. The 401 and 403 tests cover the policy that `Program.cs` puts on all controllers. |
| `UnitOfWorkBehavior` | `PromptCards.Api.UnitTests` |

The move, and moving the Scheduling and Messaging projects next to their code, is a follow-up ticket.

### When each layer runs

| Layer | Runs on | Where | Cost |
|---|---|---|---|
| 1–3 | Every PR and push to `main` | `ci.yml`, `dotnet test` on `ubuntu-latest` | Free. Docker is on the runner. |
| 4, web | Every PR touching the web app | A web workflow on `ubuntu-latest` | Free |
| 4, iOS | Every PR touching the iOS app | An iOS workflow on `macos-latest` | Free |
| 5, web | Every PR | `web-e2e` in `ci.yml`, on `ubuntu-latest` | Free. It adds a few minutes to build the images, start the stack and install a browser. |
| 5, iOS | Not on PRs (see below) | | |

**Cost:** the repo is public, and [standard GitHub-hosted runners are free for public repositories](https://docs.github.com/en/billing/concepts/product-billing/github-actions), including `macos-latest`. Only waiting time is spent. If the repo ever became private, this section would have to be redone.

**iOS E2E on PRs isn't feasible as things stand:**

- The simulator needs macOS, while the stack needs Docker with Linux containers. GitHub's macOS runners [don't support nested virtualization](https://docs.github.com/en/actions/reference/runners/github-hosted-runners), which Docker needs there.
- SQL Server doesn't run natively on macOS.
- A macOS job can't reach containers in a separate Linux job.

The iOS epic (PA-206) decides what to do instead and updates this ADR. The options are a shared test backend in Azure, which costs money, or running against one only on `main` or nightly.

## Alternatives Considered

### Alternative 1: Keep `PromptCards.Api.Tests` in process
- **Pros**: Fast, and it can inspect DI and endpoint metadata directly.
- **Cons**: It tests the API's code, not the image that ships.
- **Why not**: Integration tests are there to catch what only breaks once deployed. TaskHive decided the same.

### Alternative 2: All unit test projects in `tests/`
- **Pros**: The Scheduling and Messaging projects stay where they are, and `.dockerignore` already excludes `tests/`.
- **Cons**: A module's tests sit away from its code.
- **Why not**: TaskHive started this way and amended its ADR.

### Alternative 3: Unit, integration and UI test projects per module
- **Pros**: Each module's tests sit together.
- **Cons**: Several test projects per module, each starting its own Docker stack for integration tests.
- **Why not**: Too many projects and stacks at this size, and cross-cutting concerns don't belong to one module.

### Alternative 4: iOS E2E against production
- **Pros**: No extra infrastructure.
- **Cons**: Test data ends up in production, and tests depend on what's deployed rather than on the PR.
- **Why not**: E2E tests must not write to production.

## Consequences

### Positive
- Integration and web E2E tests run the images that ship, so a broken Dockerfile or image fails a PR, not a deploy.
- Unit tests stay fast and need neither Docker nor a host.
- PromptCards and TaskHive are laid out and tested the same way.

### Negative
- `dotnet test` on the whole solution needs Docker and is slower than in-process tests, because the images are built first.
- Token validation tests need the mock issuer to produce wrong and expired tokens, which is more work than signing them in process.

### Risks
- **An endpoint added with `Map*`** isn't seen by the `[AllowAnonymous]` check, while today's endpoint-metadata test would catch it. Only infrastructure routes, such as `/health`, may use `Map*`.
- **PRs get slower as tests grow.** Tests should share one running stack where they can, as `ApiFixture` does.
- **iOS regressions that only show up end to end** aren't caught on PRs until PA-206 decides how to run those tests.
