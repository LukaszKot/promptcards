# ADR-0001: Hosting and data on the shared portfolio platform

**Date**: 2026-11-29
**Status**: accepted
**Deciders**: Łukasz Kot (with Claude Code)
**Jira**: PA-210

## Context

PromptCards has a .NET API used by a React web client, a Swift iOS app and MCP clients. It also has nightly background work, such as purging Trash and old audit entries (spec §9.1). There's one real user today, and the app sits idle most of the day, so it should cost close to nothing while idle. The repo is public, so it can't hold secrets or cloud identifiers.

`platform` already provides most of what the app needs:

- the shared Entra External ID tenant (platform ADR-0002);
- one shared Container Apps environment (platform ADR-0004, proposed);
- one shared Azure SQL logical server with a free-tier database per app (platform ADR-0005, accepted).

This ADR decides how PromptCards uses that platform and what it provisions itself in `rg-promptcards`. It also settles spec §9.4's open question on the database.

## Decision

### Compute

- **`PromptCards.Api`** (.NET 11) runs as a **container app** in the shared environment with `minReplicas = 0`, so it scales to zero when idle.
- **`PromptCards.Jobs`** (.NET 11) runs as **Container Apps Jobs** in the same environment. A job runs only when it's triggered, and nothing is billed between runs.
  - A **scheduled** job runs nightly. It purges Trash older than 30 days and audit entries older than 1 year, and later runs the FSRS optimiser.
  - A **manually triggered** job, from the same image, runs EF Core migrations. CI starts it and waits for it to succeed before rolling out a new API revision. This meets platform ADR-0005's rule that migrations run inside Azure, because GitHub-hosted runners can't reach the SQL server.
- **ASP.NET Core Data Protection** keys are persisted to Blob Storage and protected with a Key Vault key, as platform ADR-0004 requires for .NET apps on Container Apps.

### Database

- PromptCards uses **one free-tier serverless database on the shared platform SQL server**, as platform ADR-0005 decides. It's General Purpose serverless Gen5 with `useFreeLimit = true` and `freeLimitExhaustionBehavior = BillOverUsage`, and its maximum vCores are capped low.
- **`platform` creates the database** and its users: the API's and the Jobs' managed identities, and the owner. **PromptCards owns the contents**: the schema, the EF Core migrations, and which roles its identities need.
- Connections use **Entra managed identity only** (`Authentication=Active Directory Managed Identity`). There's no SQL password anywhere.
- **The free allowance should cover this load, but not by much.** A rough estimate, at the 0.5 vCore minimum:
  - Each wake costs the activity plus the fixed 15-minute auto-pause delay.
  - Three study or editing sessions a day of about 10 minutes each come to about 37.5 vCore-minutes a day.
  - The nightly job adds about 8 vCore-minutes a day.
  - That's about 23 vCore-hours a month, against the 27.8 included (100,000 vCore-seconds).
  - Heavier months bill the overage at about $0.57 per vCore-hour (platform ADR-0005), and the database stays online.

### Media

- Media is stored in a **private Blob Storage account** in `rg-promptcards`.
- Clients get media through **short-lived user-delegation SAS URLs**: 24 hours in study packs, and short-lived redirects from `GET /api/media/{id}`. The API signs them with its managed identity, so no storage account key is used.
- Blob soft delete is on, with 7-day retention.

### Web client

- The React SPA is hosted on **Azure Static Web Apps, Free plan**, one site in `rg-promptcards`. The API is a separate container app, not an SWA-linked backend.
- Static Web Apps isn't offered in Poland Central, so the site's resource goes in **West Europe**. Spec §9.4 allows this fallback. The content itself is served from SWA's global edge.

### Container images

- Images are published to **GitHub Container Registry**: `ghcr.io/lukaszkot/promptcards-api` and `ghcr.io/lukaszkot/promptcards-jobs`.
- They're tagged `sha-<short>` on every merge to `main`, and `latest` for the newest one, as in TaskHive.
- The repo is public, so the packages are public too. Container Apps pulls them without registry credentials.

### Secrets and telemetry

- **Key Vault** with RBAC authorisation, in `rg-promptcards`. The API and Jobs read it through their managed identities. It holds the Data Protection key and any app secrets. Nothing secret goes in the repo or Terraform state.
- **Application Insights**, workspace-based, in `rg-promptcards`. It writes to the **shared Log Analytics workspace** behind the platform Container Apps environment, not a workspace of its own.
- Logging is minimal. MCP tool calls are logged with their tool name and duration, and without card content (spec §9.4).

## Alternatives Considered

### Alternative 1: A dedicated SQL server, or a paid serverless database
- **Pros**: PromptCards controls its own server's firewall and Entra admin. A paid database has no free-tier limits.
- **Cons**: a second server to configure and watch. A paid serverless database bills for every vCore-second from the first one.
- **Why not**: platform ADR-0005 already gives every app a free database on a shared server, with per-database users for isolation.

### Alternative 2: Cosmos DB or Table Storage
- **Pros**: no pause and resume, so no database cold start.
- **Cons**: PromptCards' model is relational: decks, cards, prompts, review events, and transactions spanning several of them (spec §9.3).
- **Why not**: the same reasons as platform ADR-0005. It's the wrong data model, and Cosmos serverless bills from the first request.

### Alternative 3: Media stored in SQL
- **Pros**: one store, and media is backed up with point-in-time restore.
- **Cons**: images use up the database's 32 GB free storage, and serving them keeps the database awake and spends vCore-seconds.
- **Why not**: Blob Storage is cheaper per GB, serves files directly through signed URLs and never wakes the database.

### Alternative 4: An always-on Jobs worker, or TaskHive's single host with an outbox
- **Pros**: an in-process worker needs no second deployment. TaskHive's outbox with Service Bus wakes the API only when work is due (TaskHive ADR-0001).
- **Cons**: an always-on worker can't scale to zero. An outbox and Service Bus add a queue to run and pay for.
- **Why not**: PromptCards' background work is a fixed nightly batch. A cron-triggered Container Apps Job is the simplest fit and costs nothing between runs.

### Alternative 5: Azure Container Registry
- **Pros**: private registry in the same Azure tenant, and pulls through managed identity.
- **Cons**: Basic costs about $5 a month, and it's one more resource.
- **Why not**: the images contain nothing private, since the repo is public, and GHCR is free for public packages.

### Alternative 6: A Log Analytics workspace of PromptCards' own
- **Pros**: PromptCards sets its own retention, and its ingestion cost shows up on its own resource group.
- **Cons**: another workspace to configure. Container Apps' system and console logs would still go to the environment's workspace, so the logs would be split across two places.
- **Why not**: the owner chose the shared workspace, to keep all the portfolio's logs in one place.

## Consequences

### Positive
- Idle cost is close to zero. The API and Jobs scale to zero or run only when triggered, the database is free within its allowance, and Blob, SWA Free and GHCR cost little or nothing at this scale.
- No passwords or storage keys anywhere. SQL, Blob and Key Vault are reached through managed identities.
- The app reuses `platform`'s environment, SQL server, tenant and workspace, so `rg-promptcards` holds only what's specific to PromptCards.

### Negative
- **Cold starts stack up.** The first request after idle waits for a Container Apps replica to start and for the database to resume, which can take tens of seconds. Study packs hide this for studying, but not for editing cards.
- **The free allowance has a thin margin.** About 23 of 27.8 vCore-hours a month are used at today's estimate, so busier months bill a small overage.
- **Retention is set in `platform`.** The 30-day retention in spec §9.4 depends on the shared workspace's setting, which PromptCards doesn't control.
- **`platform` must output what PromptCards needs.** That's the environment ID, the SQL server FQDN and database name, and the Log Analytics workspace ID. Today `platform/infra/main/outputs.tf` only outputs the identity tenant.
- **Two images and two Jobs** to build and deploy, besides the API.

### Risks
- **Platform ADR-0004 is still proposed.** If the shared environment changes before it's accepted, this ADR's compute section changes with it.
- **Overage from idle connections.** A tool left connected keeps the database awake. Mitigation: platform ADR-0005's "Free amount remaining" alert and cost budget, and keeping the Jobs short.
- **A failed migration blocks a release.** If the migration job fails, CI stops before the new API revision rolls out, and the old revision keeps running. Migrations must stay backward compatible with the running API for that to be safe.
- **Free-tier limit of 10 databases per subscription**, shared across the portfolio (platform ADR-0005).
