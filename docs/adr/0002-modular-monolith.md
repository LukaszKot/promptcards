# ADR-0002: Modular monolith

**Date**: 2026-11-29
**Status**: accepted
**Deciders**: Łukasz Kot (with Claude Code)
**Jira**: PA-214

## Context

Spec §9.1 calls the backend a modular monolith, but it lists layered projects: `PromptCards.Domain`, `.Scheduling`, `.Application`, `.Infrastructure`, `.Api` and `.Jobs`. With one Domain/Application/Infrastructure set, the only boundaries between cards, study, statistics, media and users would be namespaces, and nothing in the build would stop them tangling over time. TaskHive faced the same choice and split into modules (TaskHive ADR-0001).

PromptCards' core is tightly coupled, though. Spec §9.3 makes several writes single transactions:

- one card save is the card, its prompts, any reset events and an audit entry *(Proposed amendment, PA-234: the audit entry is written later, from an event; ADR-0011)*;
- one answer is a review event insert and a prompt update.

A module boundary that cut through either transaction would need a shared DbContext, which is a fake boundary, or eventual consistency between modules, which is extra machinery for one user.

## Decision

The backend is a **modular monolith**, laid out as in TaskHive. Each module lives in `src/Modules/<Module>/` as four projects: `PromptCards.<Module>.Domain`, `.Application`, `.Infrastructure` and `.Contracts`. The modules are cut so that every transaction in spec §9.3 stays inside one module.

| Module | Covers |
| --- | --- |
| Learning | Decks, presets, cards, tags, prompts, review events, study packs, Card info (§8.2), Trash, audit entries |
| Stats | The statistics in §8.2, except Card info |
| Media | Media records, Blob Storage, signed URLs |
| Identity | Users (time zone, day start) and registered MCP clients |

Building blocks live in `src/BuildingBlocks/`:

- `PromptCards.SharedKernel` holds shared base types.
- `PromptCards.Scheduling` is pure FSRS-6, learning steps, fuzz and the load balancer. It has **no dependencies**, not even SharedKernel (spec §9.1).

Boundaries are enforced by `tests/PromptCards.Architecture.Tests`:

- Domain depends on no other PromptCards project except SharedKernel and Scheduling.
- Application does not depend on Infrastructure.
- A module reaches another module only through that module's `Contracts`.
- SharedKernel depends on no other PromptCards project. Scheduling depends on nothing outside the .NET runtime.

**Stats reads Learning synchronously.** Stats owns no tables. `Learning.Contracts` exposes read-only aggregate queries, such as reviews by day and kind, prompt state snapshots and a deck's subtree, and `Learning.Infrastructure` implements them. Stats never touches Learning's tables or DbContext, so statistics are always consistent with Learning.

**One database, one DbContext per module.** Each module that stores data maps its tables to its own SQL schema: `learning`, `media` and `identity`. Other modules see a user only as a `UserId`, plus the day settings from `Identity.Contracts`.

**Two hosts** in `src/Hosts/` compose the modules: `PromptCards.Api` and `PromptCards.Jobs`, as ADR-0001 decides.

Each module is created by the first ticket that needs it. PA-214 creates Learning.

## Alternatives Considered

### Alternative 1: The layered projects listed in spec §9.1
- **Pros**: Six projects. Simpler solution.
- **Cons**: Boundaries between areas are only namespaces.
- **Why not**: The owner chose enforceable module boundaries, as in TaskHive.

### Alternative 2: Finer modules, such as Study or Trash apart from Cards
- **Pros**: Smaller modules.
- **Cons**: They cut the §9.3 transactions, so they'd need a shared DbContext or eventual consistency.
- **Why not**: The boundaries would be fake or costly.

### Alternative 3: An eventually consistent Stats with its own read models
- **Pros**: Stats is fully decoupled from Learning's storage, and statistics queries never load Learning's tables.
- **Cons**: Learning needs an outbox written in its transactions, plus a dispatcher. Stats needs a copy of every prompt's scheduling state and of the deck tree for the forecast and distributions. It has to handle undo and content resets, needs idempotent handlers, and needs a rebuild path.
- **Why not**: Not justified at this scale. The query interface can be reimplemented over read models later without changing Stats' own API, with a new ADR.

### Alternative 4: Stats kept inside Learning
- **Pros**: One module fewer.
- **Cons**: Statistics code could reach into any of Learning's internals.
- **Why not**: Stats only reads, so the boundary costs little.

## Consequences

### Positive
- Each module's internals are hidden behind its `Contracts`, and the build enforces it.
- Learning keeps its transactions in one DbContext. There's no outbox and no cross-module consistency to manage.

### Negative
- Four projects per module, so more projects than the layered set.
- Learning is much the largest module. Its internal structure (cards, study, Trash) is kept by folders only.

### Risks
- The architecture tests only see projects the test project references. Each new module's Infrastructure project must be added to `PromptCards.Architecture.Tests.csproj`.
- Statistics queries run against Learning's tables, so heavy statistics share the database's vCores with studying (ADR-0001). The §9.4 performance targets cover pack builds and answers, not statistics.
