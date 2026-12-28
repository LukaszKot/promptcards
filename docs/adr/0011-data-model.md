# ADR-0011: Data model for cards, prompts, review events, audit, MCP clients and media

**Date**: 2026-12-28
**Status**: accepted
**Deciders**: Łukasz Kot (with Claude Code)
**Jira**: PA-225

## Context

Spec §9.3 lists the tables, but some of it can't be built as written, and some choices were left open:

- `Cards.FirstFieldNorm` is indexed, but a field can be 64 KB and a SQL Server index key is limited to 1,700 bytes.
- §2 gives users a default deck and an undeletable Default preset, with no column that identifies either.
- PA-225 asks for append-only review events "at the repository level", but handlers use `DbSet`s, not repositories (ADR-0010).
- PA-223 left the kind of prompt ID open.

`Decks` and `Presets` are already deployed with rows in them, and the old API revision keeps running while a migration is applied (ADR-0001).

## Decision

### Where the tables live

- **Learning:** decks, presets, cards, card tags, prompts, review events and audit entries.
- **Identity:** MCP clients.
- **Media:** a new module (ADR-0002) with one table, `media.Media`. The Jobs host registers it, because it runs the migrations. The API registers it with its first use (PA-231).

Every row carries `UserId` and the `"User"` filter (ADR-0009), including card tags and review events.

### Domain folders

As in Tempo, TaskHive and Meal Math, each Domain project has a folder and namespace per kind of type, and an architecture test checks it:

- `Aggregates`: what is loaded and saved on its own. Prompts are aggregates of their own, not part of a card, because answering one touches only that prompt.
- `Entities`: card tags, review events and audit entries.
- `ValueObjects`: IDs, enums and values with rules.
- `Events`: domain events.

### Identifiers

- IDs are version 7 GUIDs created by the application, as `DeckId` and `PresetId` already are. A prompt's ID never changes, because its fuzz is seeded from it (spec §5.5).
- Version 7 is for consistency only. SQL Server sorts `uniqueidentifier` by its last bytes, which are random in version 7, so it doesn't reduce index fragmentation.
- An MCP client has its own ID next to its OAuth client ID, because an OAuth client ID can be a URL.
- IDs that come from outside, `ActorId` and `OAuthClientId`, are value objects too. They refuse empty values and anything over 512 characters, the column's length.

### Defaults

`IsDefault` on `Presets` and `Decks`, with a filtered unique index that allows one per user.

### Preset options

- Options with a rule are value objects that check it when created and again when loaded: daily limits, learning and relearning steps, maximum interval, leech threshold, desired retention and the FSRS parameters. Spec §5.2 lists the allowed values. Switches and enums stay plain, because every value they can hold is valid.
- `OptionsJson` stores steps as text such as `00:01:00 00:10:00`.

### Duplicates

`Cards.FirstFieldHash` replaces `FirstFieldNorm`. It's the SHA-256 of the first field with whitespace collapsed and case ignored, in `binary(32)`, indexed as `(UserId, Type, FirstFieldHash)`.

### Scheduling state

- `Prompts` has one column per field of spec §5.1. `Prompt` converts them to and from the scheduler's `PromptState`.
- `StateBeforeJson` and `StateAfterJson` hold a `PromptSnapshot`: the same fields plus suspended, buried-until, flag and position. Undo has to restore those too, for example after a leech was suspended.
- Both are null for a `stale` event, because it's never applied.
- Enums are stored as text, so reordering an enum can't change the meaning of stored rows.

### Review events are append-only

- `ILearningDbContext` offers a readable `IQueryable<ReviewEvent>` and `Append`, but no `DbSet`. PA-241 adds the removal that undo needs.
- Every column except the two states throws when a saved event is changed. A replay may rewrite the states (ADR-0003).
- Events are deleted by cascade with their prompt: when an edit removes the prompt (spec §4.4), and when Trash is purged.

### Trash

Cards and decks have `DeletedAt`. Prompts and card tags don't: their `"SoftDelete"` filter looks at their card, so prompts in Trash can't reach a queue by mistake.

### Migrations

- New required columns on `Decks` and `Presets` have database defaults, so existing rows are filled in and the old revision can keep inserting.
- The migration marks the existing decks and presets named "Default" as the defaults. No API could create any others before it.

## Alternatives Considered

### Alternative 1: Recognise the defaults by name
- **Pros**: No new columns.
- **Cons**: Breaks when one is renamed.
- **Why not**: The owner chose the flag.

### Alternative 2: Index a truncated prefix of the first field
- **Pros**: The text stays readable in the database.
- **Cons**: Long fields with the same beginning match, so every match has to be compared again.
- **Why not**: The owner chose the hash.

### Alternative 3: `DeletedAt` copied onto prompts
- **Pros**: Prompt queries don't join `Cards`.
- **Cons**: Trash and restore have to update every prompt, and the copies can disagree.
- **Why not**: The queue needs the card's deck anyway, so the join is already there. PA-247 measures it.

## Consequences

### Positive
- Isolation, Trash and append-only events are enforced by the model, not by each query.
- Statistics can query the states inside the JSON columns.

### Negative
- Every prompt query joins `Cards`.
- The same scheduling fields are listed in `Prompt` and `PromptSnapshot`.

### Risks
- **Tightening a preset rule later** makes stored presets that break it fail to load, so it needs a data migration.
- **`ExecuteUpdate` and `ExecuteDelete` bypass the append-only rule.** It guards against mistakes, not intent.
- **A user created by the old revision between the migration and the rollout** gets a deck and preset with `IsDefault = 0`. This is accepted: the window is short and sign-up is off.
- **Changing how the first field is normalised** means recomputing every hash.
