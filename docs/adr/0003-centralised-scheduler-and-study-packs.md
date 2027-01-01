# ADR-0003: Centralised scheduler with precomputed study packs and append-only answer events

**Date**: 2026-12-27
**Status**: accepted
**Deciders**: Łukasz Kot (with Claude Code)
**Jira**: PA-211

## Context

People review cards on a web app and an iPhone app, often without a connection. The API scales to zero (ADR-0001), so even online, the first request of a session can take tens of seconds.

Each answer changes a prompt's schedule. The new schedule depends on the prompt's whole answer history, the preset, the user's study day, and how many other prompts are due on each candidate day (spec §5). Content also changes on the server while a client is offline, because an AI can edit cards over MCP, and an edit restarts learning (ADR-0004).

Anki solves this by giving every client the full database and scheduler, and syncing them. That brings a sync protocol, merge conflicts and forced one-way syncs. PromptCards has two clients in different languages and one backend, and wants none of that (spec §1).

Spec §6 described the replacement but left these questions open:

- What does a pack for a **later day** contain, when the server can't know how the days before it will go?
- What happens offline when a learning prompt runs out of **precomputed outcomes**?
- Review events are immutable, but they store the state before and after. What happens to those states when a **late answer** is inserted before them?
- What happens when the user undoes an answer whose upload arrived but whose **response was lost**?

We ran `PromptCards.Scheduling` with the default options to see how large the outcome trees get. A full day here is 20 new prompts and 200 reviews, and the size is the outcomes' JSON, uncompressed and without card HTML:

| Depth | Outcomes per new prompt | Outcomes per review | Full day |
| --- | --- | --- | --- |
| 1 | 4 | 4 | 54 KB |
| 2 | 16 | 8 | 119 KB |
| **3** | **48** | **16** | **260 KB** |
| 5 | 352 | 64 | 1,244 KB |

## Decision

### The server is the only scheduler

`PromptCards.Scheduling` runs only on the server. Clients never compute a schedule and hold no copy of the database. They download packs and upload answers.

### Study packs

A **study pack** is a snapshot for one deck and one study day. It holds the queue, each prompt's HTML and content version, and every outcome already computed. Online and offline sessions both use packs.

**Outcome trees go down to depth 3.** Each prompt has an outcome for Again, Hard, Good and Easy. An outcome that keeps the prompt in intraday learning carries the next four, so three answers in a row have labels.

**Past depth 3**, the buttons have no labels. The answer is still recorded, and the prompt then leaves the session until the client gets fresh outcomes from the server. The client doesn't guess when to show it again.

**Packs for later days assume nothing has been studied since they were built:**

- Each pack is complete for its own day, with labels computed for that day.
- It holds everything in the earlier days' packs, plus its own day's batch of reviews and new prompts. The daily limits apply to each batch.
- The client skips every prompt it has answered since the pack was built.

Skipping a day is therefore safe: its prompts are also in the next day's pack.

### Answer events

Each answer is an event with a `clientEventId` made by the client. Offline, events wait in an **outbox** on the device and are sent in order when the connection returns.

- **Idempotent:** the server applies each `clientEventId` once. Sending it again does nothing, so a client can always retry.
- **Always accepted:** daily limits apply when a pack is built, not when answers arrive.

### Authoritative replay

The server runs the scheduler again for each answer, using the real `answeredAt`, clamped to no later than the receive time. The server's result wins over the label the user saw.

If an answer is older than the prompt's latest applied event, it's inserted in time order and the state is recomputed from there:

- **What happened never changes:** rating, time, duration and content version are immutable. The stored states before and after are derived from them, so replay rewrites those. Undo and Card info then stay correct.
- **Manual events are replayed by their recorded effect.** A due date picked at random from `1-7` isn't drawn again.
- **Replay uses the current preset and due counts**, because past ones aren't stored. Stability and difficulty depend on ratings, answer times and the FSRS parameters, not on earlier due dates, so load balancing can't distort them. We checked this with 20,000 random answers, scheduled with two different sets of steps, retention and due counts. Nearly every due date differed, and stability and difficulty never did.

### Siblings

*(Added by PA-241)* An answer buries the card's other prompts until tomorrow, as in Anki. The queue builder works this out from today's answers instead of the answer setting `buriedUntil` on them. An answer then still changes one prompt, and undo and late answers need no extra work. The cost is that unburying can't bring these siblings back the same day; only undoing the answer does.

### Stale versions and deleted prompts

- **Stale:** if the prompt's content version has changed since the pack was built, the answer is stored as a `stale` event and doesn't affect the schedule. The user answered a card that no longer exists in that form.
- **Deleted:** if the prompt is in Trash or gone, the answer is dropped.

- **Invalid** *(Amended by PA-241)*: if a value is missing or impossible, the answer is refused on its own and isn't stored. The rest of the batch is applied, so one bad answer can't block an outbox.

The response reports each case per event, and the client removes the event from its outbox.

### Undo

- **Never sent:** the client removes the answer from its outbox.
- **Sent, even if no response came back:** the client adds the undo to the outbox, after the answer. The server deletes the event and restores the state from before it, if it is the prompt's latest event.

Undoing an event the server doesn't have succeeds and does nothing, so an undo can be retried too.

## Alternatives Considered

### Alternative 1: Offline-first database sync, as in TaskHive
- **Pros**: Everything works offline, including editing and browsing. TaskHive has already designed a protocol for it (its ADR-0003).
- **Cons**: Two sync engines to write, plus the server's merge. Clients would still need a scheduler to show the next interval offline.
- **Why not**: TaskHive's rule is that the last write wins per field. That suits a title or a due date, but a schedule is the result of all its answers. If two devices review the same prompt, keeping only the last write loses a review.

### Alternative 2: A scheduler in each client
- **Pros**: Labels at any depth, for any number of days offline.
- **Cons**: C#, TypeScript and Swift versions of FSRS, steps, fuzz, load balancing and queue building, which must agree exactly. Every scheduling fix would need three releases, one of them through the App Store.
- **Why not**: The load balancer needs the due counts of the whole collection, which only the server has. The clients' results would differ from the server's anyway, so this is a lot of work for labels that are still approximate.

### Alternative 3: Online only
- **Pros**: The simplest option. No packs, outbox, replay or stale answers, and every label is exact.
- **Cons**: No study without a connection. Every answer waits for the network, and every session waits for a cold start.
- **Why not**: Studying on the move is a main use of the iPhone app.

## Consequences

### Positive
- One scheduler to write, test and fix. A fix reaches both clients without an app release.
- There are no merge conflicts. Reviews from two devices are both kept and replayed in order.
- Packs hide cold starts, and the next card never waits for the network.
- At depth 3, a full day's outcomes take about 260 KB of the 2 MB pack target.

### Negative
- **Offline labels are estimates.** The final due date can differ from the label, for example when due counts have changed.
- **A prompt answered offline doesn't come back on a later offline day**, even if it falls due then. It returns once the client has synced.
- **After a skipped day, a pack can exceed the daily limits**, because it holds the skipped day's batch as well as its own.
- **Offline study is limited** to downloaded decks and at most 7 days. Editing and browsing need a connection.
- An answer to a card that was edited in the meantime doesn't count towards its schedule.

### Risks
- **Later packs grow.** The pack for day 7 can hold seven days' batches, and the packs repeat each other's HTML. PA-239 should send each prompt's HTML once per download, and measure a 7-day download.
- **Wrong device clocks.** Clamping stops answers from the future, but a clock that runs slow puts answers too early. `ReceivedAt` is stored, so such answers can at least be found.
- **Browsers can delete IndexedDB data**, including answers that haven't been uploaded. The web app should ask for persistent storage and upload as soon as it can.
- **Replay after a preset change** can move a prompt to a different step than it had, because the current steps are used for old answers. This affects only prompts that receive a late answer.
