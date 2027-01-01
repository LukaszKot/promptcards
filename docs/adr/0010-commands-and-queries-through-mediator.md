# ADR-0010: Commands and queries through Mediator, with a unit of work that saves

**Date**: 2026-12-27
**Status**: accepted
**Deciders**: Łukasz Kot (with Claude Code)
**Jira**: PA-221

## Context

PA-221 added the first use cases: provisioning a user, reading the signed-in user and changing their time zone. They began as a `UserService` that controllers called directly and that saved its own changes. Each new use case would grow that service, and each one would decide on its own when to save.

Tempo (ADR-0014), TaskHive (ADR-0008) and Meal Math (ADR-0004) dispatch commands and queries through Mediator. The owner wants PromptCards to work the same way.

## Decision

### Messages and handlers

- **Use cases are commands and queries** dispatched through [Mediator](https://github.com/martinothamar/Mediator) (`Mediator.Abstractions` and `Mediator.SourceGenerator` 3.x, MIT).
- **Messages** are records in the module's Contracts project and carry primitives, for example `ChangeTimeZoneCommand` and `GetMeQuery`.
- **Handlers** live in the module's Application project under `Commands/` and `Queries/`. They're public, because the source generator runs in the API host and must see them.
- **Controllers and filters send messages through `ISender`.** An architecture test fails if a controller depends on anything in a module except its Contracts.
- **Handlers never send through Mediator** *(Amended by PA-231)*. Only hosts do. A handler reads its own module's data with LINQ. For another module's data it calls a provider, an interface in that module's Contracts such as `IReferencedMediaProvider`, implemented in its Application project as in TaskHive. An architecture test fails if a module uses `ISender`, `IMediator` or `IPublisher`.
- **Expected failures** are returned as a `Result`, which the message declares as its response. Exceptions are for bugs and infrastructure faults.
- **An error has a type** *(Amended by PA-234)*: `Validation` (the default), `NotFound` or `Conflict`, as in TaskHive and Meal Math. Controllers turn it into 400, 404 or 409.
- **Value objects** check their own rules in a `Create` factory that returns `Result<T>`, as in Tempo. `IanaTimeZone` and `DayStartHour` are the first.
- **IDs have their own types** in the domain, such as `DeckId` and `PresetId`, with `New()` for new rows. An architecture test fails on a raw `Guid` property in a Domain project. Messages still carry `Guid`.
- **Handlers and domain code chain steps with `OnSuccess`** (`PromptCards.SharedKernel/Results`), which runs the next step only on success and otherwise carries the error through. Code that acts on the failure itself, such as a controller or `UnitOfWorkBehavior`, checks `IsFailure` instead.

### Data access and saving

- **Each module's Application project defines `I<Module>DbContext`** with its `DbSet`s. If the module has commands, the interface extends `IUnitOfWork` (`PromptCards.SharedKernel/Persistence`) and Infrastructure also registers the DbContext as `IUnitOfWork`.
- **Handlers never save.** `UnitOfWorkBehavior`, a pipeline behavior in the API host, runs for commands only. After the handler returns, it saves every `IUnitOfWork` in the scope.
- **A command that returns a failed `Result` isn't saved.** Queries never save.
- **Integration event handlers** aren't Mediator messages. The dispatcher runs them and saves their changes with the inbox row (ADR-0008).
- **A lost unique-key race** surfaces as a `DbUpdateException` from the save. Only the host matches SQL Server error numbers. Today the one case is concurrent first requests in `UserFilter` (ADR-0009), which counts as success.
- **Any other lost race** *(Amended by PA-234)*, on a unique key or a `RowVersion`, becomes 409 in `WriteConflictFilter`, as in Tempo. A content edit reads the prompts before the card, so an edit saved in between is always noticed, by `RowVersion` or because the two no longer match.

### Differences from Tempo

Tempo also has `OnSuccess` overloads for a next step and for async code. Nothing here needs them yet, so each comes with the first use case that does. `Result.Combine` and the mapping overloads came with PA-225. The first async overloads came with PA-234.

## Alternatives Considered

### Alternative 1: Application services called by controllers
- **Pros**: Less indirection and no packages.
- **Cons**: Services grow with every use case, and each method has to remember to save.
- **Why not**: The owner wants the same structure as in the other apps.

### Alternative 2: MediatR
- **Pros**: The best-known API.
- **Cons**: Since v13 it's under the Reciprocal Public License 1.5 or a commercial license.
- **Why not**: Mediator offers the same model under MIT, with compile-time dispatch.

## Consequences

### Positive
- One small handler per use case, and saving lives in one place.
- The REST API and the MCP server can send the same messages.

### Negative
- One more indirection between a controller and its use case.
- Tests that call a handler directly have to save themselves, as `IsolationFixture` does.

### Risks
- **Contexts save one after another, without a shared transaction.** A command should change only its own module; other modules react through integration events.
- **After a failed command, its changes stay in the change tracker,** so a later command in the same request would save them. A request must not send another command after a failure.
