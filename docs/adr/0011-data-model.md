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
- `Services`: interfaces for what the domain needs from outside. `IHtmlValidator` is the first.

A Domain project references no third-party library. Another architecture test checks that.

### Identifiers

- IDs are version 7 GUIDs created by the application, as `DeckId` and `PresetId` already are. A prompt's ID never changes, because its fuzz is seeded from it (spec §5.5).
- Version 7 is for consistency only. SQL Server sorts `uniqueidentifier` by its last bytes, which are random in version 7, so it doesn't reduce index fragmentation.
- An MCP client has its own ID next to its OAuth client ID, because an OAuth client ID can be a URL.
- IDs that come from outside, `ActorId` and `OAuthClientId`, are value objects too. They refuse empty values and anything over 512 characters, the column's length.

### Defaults

`IsDefault` on `Presets` and `Decks`, with a filtered unique index that allows one per user.

### Value objects

Anything with a rule is a value object that checks it when created. Two kinds, stored differently:

- **A single value**, such as `DeckName`, `Tag`, `PromptOrdinal`, `PromptFlag`, `FirstFieldHash` or `MimeType`, is stored through a converter and checked again when loaded. Queries can compare it for equality and sort by it.
- **A group, or a number that is summed or compared**, is an EF Core complex type over plain columns: `PromptContent`, `PromptSchedule` and its parts (`StepIndex`, `ScheduledDays`, `PromptMemory`, `ReviewCount`, `LapseCount`, `NewPosition`), `PromptOverrides`, `AnswerDuration` and `FileSize`. A converter would stop SQL from using `SUM` or `>` on them. EF Core fills these in without calling `Create`, so they aren't checked again when loaded.

`PromptContent` holds two `HtmlFragment`s, the question and the answer. `HtmlFragment.Create` takes an `IHtmlValidator` and refuses HTML that it rejects. `AngleSharpHtmlValidator` in Infrastructure runs an HTML5 parser and rejects any HTML with an error, such as an unclosed or misnested tag, an unescaped `<`, or a whole document instead of a fragment.

- **Parsing:** the value is parsed inside a full document, because AngleSharp's `ParseFragment` doesn't report errors.
- **Loading:** stored HTML isn't parsed again. It would slow down study packs, and a stricter parser version could make saved prompts unreadable.
- **Well formed doesn't mean safe.** `<script>…</script>` is valid HTML. Sanitising stays with rendering (ADR-0004, PA-229).
- **Dependency:** only Infrastructure references AngleSharp, which HtmlSanitizer already needs (ADR-0004).

Text limits are the column lengths. A tag ignores case. A prompt's ordinal is 1–50 and a media file is at most 5 MB (spec §4.2). Stability and difficulty use the FSRS ranges (spec §5.4). A step index, review count or lapse count is 0 or more, and an interval is 0–36,500 days. A new-queue position can be any whole number, including negative ones, because a reset prompt goes before the lowest position (spec §4.4).

Timestamps, switches, `Decks.Description` and `AuditEntries.DiffJson` stay plain, because they have no rule of their own. `CardFields` gets its 64 KB limit with rendering and field validation (PA-229).

A sign-in name that is blank or over 256 characters is dropped, so it can't block the user. The migration clears blank names stored earlier.

### Preset options

- Options with a rule are value objects that check it when created and again when loaded: daily limits, learning and relearning steps, maximum interval, leech threshold, desired retention and the FSRS parameters. Spec §5.2 lists the allowed values. Switches and enums stay plain, because every value they can hold is valid.
- `OptionsJson` stores steps as text such as `00:01:00 00:10:00`.

### Duplicates

`Cards.FirstFieldHash` replaces `FirstFieldNorm`. It's the SHA-256 of the first field with whitespace collapsed and case ignored, in `binary(32)`, indexed as `(UserId, Type, FirstFieldHash)`.

The index is unique outside Trash *(Amended by PA-234)*, because duplicates are never allowed. Of two simultaneous creates, the second gets a 409.

### Search text

*(Amendment proposed by PA-238)*

- `Cards.SearchText` holds a card's fields, one per line, as `nvarchar(max)`. The card sets it together with `FirstFieldHash`.
- Searching `FieldsJson` directly isn't possible: `JSON_VALUE` returns at most 4,000 characters and gives null for a longer field, while a field can be 64 KB. The raw JSON can't be searched either, because it holds property names and escapes line breaks and quotes.
- It isn't indexed. A text search scans the user's cards, which took about 0.4 s with 10,000 cards and 100,000 prompts on a laptop. Joining text with `or` to a `rated:` filter checks the text once per prompt, which took 6 to 10 s on the same data.
- The migration fills it in for existing cards. A card that the old API revision creates or edits between the migration and the rollout can't be found by its new text until it's edited again. This is accepted, because the window is short.

### Audit entries come from events

*(Amended by PA-234)*

- A card raises `CardCreated`, `CardUpdated` or `CardDeleted`, with its content before and after. The event goes through Learning's own outbox and the queue (ADR-0008), and a Learning handler writes the audit entry in its own transaction.
- The outbox row commits with the card, so every saved write gets its entry, and a refused one gets none. The inbox keeps a redelivered event from adding a second.
- An entry appears shortly after the write, not with it. `At` is the time of the write, so entries keep their order whenever they arrive.
- **Decks work the same way** *(Amended by PA-230)*, with `DeckCreated`, `DeckUpdated` and `DeckDeleted`. Deleting a deck raises one event for it and one for each subdeck, with the number of cards that went to Trash. Those cards raise no event of their own, because a deck of 10,000 cards would send 10,000 messages. Presets raise no events.

### Scheduling state

- `Prompts` has one column per field of spec §5.1, grouped in the model as `PromptSchedule` and `PromptOverrides`. `PromptSchedule` converts to and from the scheduler's `PromptState`, refuses a state with an invalid value, and keeps a queue position only while the prompt is New.
- `StateBeforeJson` and `StateAfterJson` hold a `PromptSnapshot`: the same schedule and overrides. Undo has to restore those too, for example after a leech was suspended.
- Both are null for a `stale` event, because it's never applied.
- Enums are stored as text, so reordering an enum can't change the meaning of stored rows.

### Review events are append-only

- `ILearningDbContext` offers a readable `IQueryable<ReviewEvent>` and `Append`, but no `DbSet`. `Remove` exists only for undo *(Amended by PA-241)*.
- Every column except the two states throws when a saved event is changed. A replay may rewrite the states (ADR-0003).
- An answer that added the `leech` tag to its card has the reason `leech`, so undo knows to remove the tag *(Amended by PA-241)*.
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
- Card text is stored twice, in `FieldsJson` and `SearchText` *(amendment proposed by PA-238)*.
- Six value objects aren't checked when loaded, so a bad value written by SQL would go unnoticed.

### Risks
- **Tightening a rule later** makes stored rows that break it fail to load, so it needs a data migration.
- **`ExecuteUpdate` and `ExecuteDelete` bypass the append-only rule.** It guards against mistakes, not intent.
- **A user created by the old revision between the migration and the rollout** gets a deck and preset with `IsDefault = 0`. This is accepted: the window is short and sign-up is off.
- **Changing how the first field is normalised** means recomputing every hash.
