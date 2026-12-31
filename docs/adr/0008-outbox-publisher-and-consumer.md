# ADR-0008: Outbox, publisher and in-API consumer for integration events

**Date**: 2026-12-27
**Status**: accepted
**Deciders**: Łukasz Kot (with Claude Code)
**Jira**: PA-540

## Context

ADR-0007 gives PromptCards one Service Bus queue, `integration-events`, and a scale rule that wakes the API when a message arrives. Nothing writes to the queue or reads from it yet. PA-221 is the first ticket that needs it: Identity publishes `UserCreated`, and Learning creates the user's default deck and preset.

Three constraints shape the design:

- An event must survive a crash between saving a change and sending the event.
- The Basic tier has no topics and no duplicate detection. One queue serves every module, and the consumer has to handle duplicates.
- The database's free allowance has a thin margin (ADR-0001), so the publisher must not keep the database awake while the API is idle (ADR-0007, Risks).

Tempo solved the same problem in its ADR-0011. This decision follows it, and the differences are listed below.

## Decision

A new building block, `PromptCards.Messaging`, holds the outbox, the publisher, the consumer and the inbox.

### What modules see

`PromptCards.SharedKernel` has the types that modules code against:

- **`IIntegrationEvent`**: an event another module can react to. Its `UserId` (a `Guid?`) is the user the event belongs to, if any.
- **`IIntegrationEvent<TSelf>`**: adds a static `EventType`, a stable name such as `identity.user-created`. Renaming the record doesn't change the name in the message.
- **`IIntegrationEventHandler<TEvent>`**: `Task<Result> HandleAsync(TEvent, CancellationToken)`. A failed `Result` and an exception both count as a failure.
- **`AggregateRoot<TId>`** and **`IDomainEvent`**: aggregates raise domain events, and the outbox collects them.
- **`UserContext`**: a scoped holder for the user the current work runs for. Its `Id` throws when no user is set.

Integration events are records in the publishing module's `Contracts`, with plain types such as `Guid`.

A module's Domain, Application and Contracts don't reference `PromptCards.Messaging`. Only its Infrastructure does, to register the outbox and handlers and to map the tables. The architecture tests check this.

### Outbox

- Each publishing module has an `OutboxMessages` table in its own schema.
- The module's Infrastructure maps its domain events to integration events. Domain events without a mapping are dropped.
- An EF Core interceptor runs before every save. It maps the tracked aggregates' domain events and adds outbox rows to the same context, so they commit with the change or not at all.
- The row's ID is a UUIDv7 and becomes the Service Bus message ID.
- **Large payloads** *(Proposed amendment, PA-234)*: Basic refuses messages over 256 KB. A payload over 192 KB stays in its outbox row, and the message carries only its ID and a marker. The consumer then reads the payload from the outbox row, so an event can be any size.

### Publisher

- One hosted service per publishing module sends unsent rows, oldest first and 50 at a time, then sets `SentAt`.
- It runs when the API starts, and right after a commit that added outbox rows.
- If a send or the run itself fails, it runs again after 30 seconds. Otherwise it waits for the next commit and doesn't query the database.
- If the API stops between sending and setting `SentAt`, the row is sent again. Delivery is at least once.
- `max_replicas` is 1, so rows aren't locked.

### Consumer and inbox

- One hosted service reads the queue with peek-lock, one message at a time.
- Each message goes to every handler registered for its type. Each handler runs in its own scope, with `UserContext` set to the message's user.
- Each consuming module has an `InboxMessages` table in its own schema, keyed by message ID and handler. A handler's changes and its inbox row commit in one transaction. A handler that already has its row is skipped.

| Case | What happens to the message |
| --- | --- |
| Every handler succeeded, or had already run | Completed |
| A handler failed | Left until its 1-minute lock expires, then delivered again. Handlers that succeeded are skipped. After 10 deliveries, Service Bus dead-letters it. |
| No handler for the type | Logged, then treated like a failed handler. During a rollout the old revision can receive an event that only the new one handles, so completing it would lose the event. |
| The payload, message ID or user ID can't be read, or the payload lacks a field | Dead-lettered at once |
| A large payload's outbox row doesn't exist *(Proposed amendment, PA-234)* | Dead-lettered at once |

### Configuration

The API reads the `ServiceBus` section. In Azure it uses `FullyQualifiedNamespace`, `QueueName` and `ClientId`, and signs in as `id-promptcards-api`. `ConnectionString` is only for the emulator in tests.

Without these settings the API still starts. The publisher and consumer don't run, and outbox rows wait.

The jobs don't publish or consume.

### Differences from Tempo

| Area | Tempo | PromptCards | Why |
| --- | --- | --- | --- |
| Publisher while idle | Queries every 30 seconds | Doesn't query | ADR-0007's risk about the database allowance |
| Event owner | `AccountId`, `AccountContext` | `UserId`, `UserContext` | Spec §9.3 |
| No handler for the type | Completed | Left in the queue | An event must survive a rollout |
| Payload with missing fields | Handled with default values | Dead-lettered | Handlers must not save data for an empty ID |
| `Result` | Also `Result<T>` and helpers | Only `Result` and `Error` | Nothing needs the rest yet |

## Alternatives Considered

### Alternative 1: A 30-second sweep, as in Tempo
- **Pros**: Finds any row, however it was missed.
- **Cons**: Queries the database for as long as a replica runs, so an API kept up by traffic that needs no data also keeps the database awake.
- **Why not**: The commit signal and the start-up run cover the same rows without that cost.

### Alternative 2: No check at start-up
- **Pros**: An API start that needs no data, such as a bot's request, wouldn't wake the database.
- **Cons**: It needs another interceptor to detect the first use of the database, and rows left by a crash wait longer.
- **Why not**: The owner chose the simpler start-up run.

### Alternative 3: Handlers signal failure only by throwing
- **Pros**: No `Result` type.
- **Cons**: Expected failures become exceptions, and handlers differ from Tempo's.
- **Why not**: The owner chose `Result`, as in Tempo.

### Alternative 4: Idempotent handlers and no inbox
- **Pros**: No inbox tables.
- **Cons**: When one of several handlers fails, the others run again too, so each one has to be idempotent by design.
- **Why not**: The inbox handles this once for every handler.

## Consequences

### Positive
- An event can't be lost between a change and its delivery. A crash causes a second send, which the inbox absorbs.
- An idle API doesn't touch the database.
- A module adds publishing or handling with a registration and a table mapping.

### Negative
- Other modules see a change late: usually within moments, and up to about 30 seconds plus a cold start if the message has to wake the API.
- Every API start queries each outbox and so wakes the database, even when a bot caused the start.
- Every publishing or consuming module carries an extra table and its migration.

### Risks
- **Rows that miss the signal** wait for the next save or API start. The signal fires for EF Core's own saves and transactions. A transaction committed outside EF Core wouldn't trigger it.
- **Rows left when a replica stops** wait until the API next starts. An unsent row can't wake the API itself.
- **Rows that can never be sent** are retried while a replica runs. If 50 of them pile up, newer rows wait behind them. Old outbox and inbox rows are never deleted either. A follow-up ticket covers both.
- **Cleaning up outbox rows** (PA-545) must keep them longer than the queue's message time-to-live, because the consumer reads large payloads from them *(Proposed amendment, PA-234)*.
- **An event that no module handles** ends up dead-lettered, so a module should map only events that have a handler.
- **A handler that always fails** keeps a replica running for about 10 minutes, until the message is dead-lettered.
- **A second replica** would send rows twice. The inbox makes that harmless, but rows need locking before `max_replicas` goes above 1.
