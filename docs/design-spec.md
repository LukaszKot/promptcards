# PromptCards — Product & Design Specification

**Date**: 2026-11-28
**Status**: draft (living spec)
**Owner**: Łukasz Kot (with Claude Code)
**Jira**: not yet created (project PA, label `promptcards`)

> This file is the source of truth for PromptCards requirements. Change it in the same PR as any work that depends on the change, and record the change in the Decision log.
> The research it was derived from is in [`reference/anki-reverse-engineered.md`](reference/anki-reverse-engineered.md). That file is background only and is **not** a requirement.

**Reading rules for implementers:**
- Text marked **Proposed** is a design choice made while writing this spec. It still needs the owner's confirmation.
- Text marked **To decide** is not yet a requirement.
- Everything else is a requirement.

---

## 1. Overview

PromptCards is a spaced-repetition flashcard app inspired by Anki. It keeps Anki's scheduling behaviour: **FSRS-6 with learning steps, fuzz and load balancing** (§5). It changes three things:

1. **AI-first content management over MCP.** A remote MCP server lets AI assistants such as Claude add, modify and delete cards, and read learning progress. This is the main way content gets in.
2. **Edits restart learning.** When a card's content changes, every affected prompt is learned again from the beginning, exactly as if it were new (§4.4).
3. **Centralised core.** The backend holds the only copy of the data and runs the only scheduler. Clients don't sync databases. They download a *study pack* that lets them review offline, then upload answers as append-only events (§6). This removes Anki's sync protocol and its merge conflicts.

**Platforms:** a React web app and a native Swift iPhone app (no iPad layout), both on one .NET backend hosted in the portfolio's shared Azure Container Apps environment.

**Users:** built as multi-user (each user's data is isolated), with one real user today. There is no deck sharing between users. PromptCards is free, with no plans or billing.

**Not a goal:** compatibility with Anki's files, database or sync. Anki is inspiration only.

---

## 2. Glossary and domain model

| Term | Meaning |
|---|---|
| **Card** | What the user (or AI) writes: a card type plus content fields. Equivalent to an Anki *note*. |
| **Prompt** | One schedulable question produced by a card. A Basic card has 1 prompt, Basic + Reverse has 2, and a Cloze card has one per cloze number. Equivalent to an Anki *card*. |
| **Deck** | A hierarchical container of cards (`Parent::Child`). Studying a deck includes its subdecks. |
| **Preset** | Scheduling options shared by several decks. |
| **Review event** | An immutable record of one answer, or of one scheduling action such as reset, suspend or reschedule. |
| **Content version** | A counter on each prompt that increases whenever the prompt's rendered content changes. Scheduling state always belongs to the current version. |

```
User 1─* Deck (tree) *─1 Preset
User 1─* Card *─1 Deck
Card 1─* Prompt 1─* ReviewEvent
Card *─* Tag
User 1─* Media (images referenced from card content)
User 1─* AuditEntry (every content change, with its actor: UI, or MCP client name)
```

| Entity | Key attributes | Rules |
|---|---|---|
| User | Entra object id (the key), display name (none if blank or over 256 characters), time zone (default UTC), day-start hour (default 4), default deck | One per Entra account. The first sign-in creates the user. A "Default" deck and a "Default" preset appear shortly after it, not within it, so clients must tolerate their absence. |
| Deck | Name, parent, preset, description, created, deleted | Names are unique among siblings and can't contain `::`. Whitespace around a name is dropped. Deleting a deck moves it, its subdecks and their cards to Trash (§4.5). The Default deck can't be deleted, and neither can a deck that contains it. It can be renamed and moved. |
| Preset | Name, options (§5.2), FSRS parameters, desired retention | The Default preset can't be deleted, but it can be renamed and changed. Deleting a preset moves its decks to Default, including those in Trash. Names needn't be unique. |
| Card | Deck, type, fields, tags, source (UI or MCP client), created, updated, deleted | Types are fixed (§4.1). |
| Prompt | Card, ordinal, content version, scheduling state (§5.1), flag, suspended, buried-until | The prompts of one card are *siblings*. |
| ReviewEvent | Prompt, content version, kind, rating, answered at, duration, device, client event id, state before and after | Append-only. Only undo removes a single event (§6.4); otherwise events are deleted only together with their prompt (§4.4, §4.5). What happened never changes, but a replay can rewrite the states before and after (§6.2). |
| Media | SHA-256, MIME type, size, blob path, unreferenced since | Deduplicated per user by hash. Referenced from Markdown by `media:<id>` URL. Deleted after 30 days without a reference (§4.5). |
| Tag | Name (hierarchical via `::`) | Belongs to a card. Special tag: `leech`. |
| AuditEntry | Actor (user, or MCP client id and name), action, entity, before/after diff, time | Shown in the Activity screen. Kept for 1 year. |

---

## 3. Feature summary

| Area | v1 | Later |
|---|---|---|
| Card types | Basic, Basic + Reverse, Basic (optional reverse), Cloze | Type-in answer, image occlusion |
| Content | Markdown (GFM), LaTeX math, code highlighting, images | Audio, TTS |
| Scheduling | FSRS-6 with default parameters, learning and relearning steps, fuzz, load balancer, sibling burying, leeches | Per-user FSRS optimisation, Easy Days, workload simulator |
| Study | Web and iOS, online and offline (study packs), undo, flag, suspend, bury, edit during review | Custom study / filtered decks, auto-advance |
| Content management | MCP (main channel), web editor, iOS quick add and edit, browse and search, bulk operations, Trash, Activity log | CSV import |
| Progress | Stats screens, MCP progress tools | — |

---

## 4. Cards

### 4.1 Card types (fixed)

Users can't define their own fields or templates.

| Type | Fields | Prompts |
|---|---|---|
| Basic | Front, Back, Extra (optional) | 1: Front → Back |
| Basic + Reverse | Front, Back, Extra | 2: Front → Back, and Back → Front |
| Basic (optional reverse) | Front, Back, Extra, AddReverse (flag) | 1, or 2 when AddReverse is set |
| Cloze | Text, Extra | One per distinct `cN` in Text |

- **Fields:** Extra is optional. The other fields of a type are required, and a field the type doesn't have is rejected. A blank field counts as missing.
- **Rendering:** the question side shows the prompt's source field. The answer side shows the question, a divider, then the answer field and Extra if it isn't empty. For Cloze, the answer side shows only the filled-in text and Extra, because repeating the question would show the same sentence twice.
- **Cloze syntax** (same as Anki): `{{c1::answer}}` and `{{c1::answer::hint}}`.
  - Several deletions can share one number.
  - `{{c1,2::x}}` belongs to prompts 1 and 2.
  - Nesting is allowed only when strictly contained.
  - On prompt *N*, the `cN` deletions are shown as `[...]` (or `[hint]`). Every other cloze shows its plain text.
  - The hidden text, and the same text on the answer side, is marked so that it stands out. Text inside math or code, or spanning several lines, isn't marked.
  - Braces inside a deletion are paired before its closing `}}` is looked for, so `{{c1::\frac{a}{b}}}` works. Anki ends it at the first `}}`.
  - A hint starts at the first `::` that isn't inside braces.
  - A deletion that is unclosed, empty or numbered outside 1–50 is rejected with a reason, as is a Cloze card without any deletion.
- **Changing a card's type** is allowed. It is treated as a content edit (§4.4).

### 4.2 Content format

- Fields hold **Markdown**: CommonMark + GFM tables, task lists and strikethrough.
- Math uses `$…$` and `$$…$$` (KaTeX). Fenced code blocks get syntax highlighting when they name a language in highlight.js's common set.
- Images use `![alt](media:<id>)`. Images from any other URL are removed. An image that isn't available shows its alt text.
- Raw HTML is never interpreted. It is shown as the text the author typed, so `List<int>` stays readable.
- **The server renders.** The backend (Markdig) renders each prompt into sanitised question and answer HTML. Both clients show that HTML in a web view with shared CSS, KaTeX and a highlight.js theme. This gives one rendering everywhere, and it lets the server compute the content hash (§4.4). See [ADR-0004](adr/0004-server-side-rendering-and-reset-rule.md).
- **Links** keep their target only for `http`, `https` and `mailto`.
- **Image files** are PNG, JPEG, GIF, WebP or SVG, recognised by their bytes. SVG is sanitised on upload: scripts, handlers, SVG animation elements and anything loaded from outside the file are removed, and one nested more than 256 levels deep is refused. See [ADR-0013](adr/0013-media-storage-and-cleanup.md).
- **Limits:** 64 KB (65,536 bytes of UTF-8) per field. Images up to 5 MB each. 1 GB (1,073,741,824 bytes) of media per user. Each card has 1–50 prompts; for cloze, numbers above 50 are rejected.
- **Duplicates:** a card is a duplicate when its first field (Front or Text), with whitespace and case normalised, matches another card of the same type for the same user. Cards in Trash don't count. Duplicates are never allowed. Creating cards skips them (§7.3, §9.2), including a second equal card in the same batch. An edit that would make one is refused, and the editor warns before saving.

### 4.3 Editing surfaces

- **Web:** Add and Edit screens with a Markdown editor and live preview. They have a cloze button (`Ctrl/⌘+Shift+C`; Alt reuses the current number), image paste and drag and drop, deck and type pickers, and a tag editor with autocomplete. `Ctrl/⌘+Enter` saves.
- **iOS:** quick add, and editing from the study screen or browse.
- **MCP:** §7.

### 4.4 The reset rule: content edits restart learning

The rule applies to every edit, whether it comes from MCP, web or iOS.

1. When a card is saved, the server renders every prompt from both the old and the new content, and computes `contentHash = SHA-256(normalised question HTML + "\u001F" + normalised answer HTML)` for each. Normalisation collapses whitespace, except inside code blocks. Both renders use the current renderer and the hashes aren't stored, so a renderer upgrade never resets a prompt ([ADR-0004](adr/0004-server-side-rendering-and-reset-rule.md)).
2. **Each prompt whose old and new hashes differ is reset:**
   - its content version increases by 1;
   - its state becomes **New**, with stability, difficulty, reps, lapses, step and due cleared;
   - it moves to the **front** of the new queue, so it is relearned soon: its position becomes one less than the lowest current new position. Prompts reset by the same save share that position. It still counts against the new-prompts-per-day limit;
   - a `reset` review event is written, with reason `content-edit` and the **new** content version, because it opens that version's history.
3. Prompts whose rendered content didn't change keep their schedule. For example, editing only the Back of a Basic + Reverse card changes both prompts, because each shows Back on one side. Adding a new cloze number in a Cloze card changes the existing cloze prompts too, because they now show that text as plain text.
4. **New prompts**, such as a new cloze number or AddReverse being switched on, are created as New, at the end of the new queue. **Prompts that disappear**, such as a cloze number that was removed, are deleted along with their events.
5. **Not content edits:** changing deck, tags, flag, suspended or buried state, or the order of tags. These never reset a prompt.
6. **History is kept.** Older review events stay, marked with their old content version.
   - They are excluded from the prompt's current state and from its card-level progress.
   - They still count in collection-level statistics, such as reviews per day and time spent, and later as FSRS optimiser training data. They show how this user's memory behaves, even though they no longer describe this card's content.
7. Suspended state survives a reset. A suspended prompt stays suspended, just as New. Its flag and buried state survive too.
8. The UI shows the consequence before saving: *"Saving will restart learning for 2 prompts."* MCP responses list the reset prompts (§7.3).

### 4.5 Deletion and Trash

- Deleting cards or decks, from any surface, is a **soft delete** into Trash for **30 days**, then a nightly job purges them.
- Deleting a deck also deletes its subdecks and all their cards.
- Trash can restore whole cards with their schedule and history. A deck that is restored brings back its cards that are still in Trash.
- **Media** that no prompt has shown in any nightly run for 30 days is deleted by that job. Cards in Trash still count. Uploading the same file again restarts the 30 days.
- **Why:** MCP lets an AI delete content. Trash plus the Activity log makes AI mistakes recoverable.

---

## 5. Scheduling

The scheduler is a pure, deterministic .NET library, `PromptCards.Scheduling`. It has no I/O and is the only implementation in the system. Clients never compute schedules (§6).

### 5.1 Prompt state

| Field | Meaning |
|---|---|
| `state` | `New`, `Learning`, `Review` or `Relearning` |
| `step` | Index into the learning or relearning steps (Learning/Relearning only) |
| `dueAt` | UTC instant. Intraday learning is due at an exact time. Review and interday learning are due at the user's day start of the due day. |
| `scheduledDays` | Last interval in days (Review). 0 in every other state. |
| `stability` (S), `difficulty` (D) | FSRS memory state. Null while New. |
| `lastReviewedAt` | UTC instant of the last answer, or of "set due date" on a New prompt (§5.8) |
| `reps`, `lapses` | Counters within the current content version |
| `newPosition` | Order in the new queue (New only) |
| `suspended`, `buriedUntil`, `flag` (0–7) | Overrides. Burying ends at the next day start. |

**Day model:**
- The *study day* starts at the user's day-start hour (0–23, default 04:00) in the user's time zone.
- `dayNumber = floor((local time − dayStartHour) / 1 day)`. Elapsed days for FSRS are differences of day numbers, as in Anki, and never less than 0.
- **Clock changes:** if the day-start hour is skipped, the study day starts when the clock jumps. If it occurs twice, the study day starts at the first one.
- **Learn-ahead limit:** 20 minutes.
- **Young/mature boundary:** an interval of 21 days.

### 5.2 Preset options

This is a reduced set of Anki's options. Defaults follow Anki.

| Option | Default |
|---|---|
| New prompts per day | 20 (0 or more) |
| Maximum reviews per day | 200 (0 or more) |
| New prompts ignore review limit | off |
| Learning steps | `1m 10m` (at least one step, each longer than 0) |
| Relearning steps | `10m` (may be empty; each step longer than 0) |
| Desired retention | 0.90 (allowed 0.70–0.97) |
| Maximum interval | 36,500 days (allowed 1–36,500) |
| Leech threshold | 8 lapses (0 disables). Action: tag `leech` + suspend, or tag only (default: suspend). |
| Bury new / review / interday-learning siblings | on / on / on |
| New prompt order | by position (cards in creation order; a card's prompts share a position and go by ordinal) |
| New/review mix | mix with reviews |
| Interday learning/review mix | mix with reviews |
| Review sort order | due date, then random |
| FSRS parameters | the FSRS-6 defaults (§5.4) |

Daily limits apply per deck. A parent deck's limit also caps its subdecks while the parent is being studied, as in Anki (§5.7). Options are not retroactive: existing due dates stay until the next answer.

**Steps** are written as whole numbers with a unit, `s`, `m`, `h` or `d`, separated by spaces, such as `1m 10m 1d`. A step is at most 36,500 days.

### 5.3 Learning and relearning steps

This is Anki's step machine. The ratings are Again (1), Hard (2), Good (3) and Easy (4).

| Rating | While steps remain | After the last step |
|---|---|---|
| Again | Back to step 0. Delay = steps[0]. | — |
| Hard | Same step. On the first step, delay = mean of steps[0] and steps[1]. On a later step, delay = current step. With a single step, delay = 1.5 × step, but no more than step + 1 day. | — |
| Good | Next step, with its delay | **Graduate:** interval = FSRS Good interval |
| Easy | **Graduate at once:** interval = FSRS Easy interval, and always at least the fuzzed Good interval + 1 | same |

- **Interday learning:** a step delay that crosses the next day start makes the prompt due at the start of that day.
- **Lapse:** Again on a Review prompt sets `lapses += 1` and moves it to Relearning step 0. When relearning finishes, the interval comes from FSRS's post-lapse stability, with a minimum of 1 day. With no relearning steps, the prompt goes straight back to Review.
- **Leech check:** on each lapse, the prompt is a leech when `lapses ≥ threshold` and `(lapses − threshold) % ceil(threshold/2) == 0`.
- **Same-day answers** (0 elapsed study days) update S and D with the FSRS-6 short-term formula. Later answers use the normal formulas (§5.4), in Learning and Relearning too. In both cases, the delay in Learning and Relearning still comes from the steps.
- **Shortened steps:** if the preset now has fewer steps than the prompt's `step`, the prompt counts as being on the last step. A Relearning prompt whose preset no longer has relearning steps goes to Review on any answer.

### 5.4 FSRS-6

The ratings are G ∈ {1, 2, 3, 4}. Indices are zero-based, with `w[0..20]`. Elapsed time `t` is in days.

```
factor   = 0.9^(−1/w20) − 1
R(t,S)   = (1 + factor·t/S)^(−w20)
I(r,S)   = S/factor · (r^(−1/w20) − 1)                         # interval for desired retention r
S0(G)    = w[G−1]
D0(G)    = w4 − e^(w5·(G−1)) + 1                               # clamped to [1, 10] as a first answer's difficulty
D'       = D + (−w6·(G−3))·(10−D)/9
D_next   = clamp(w7·D0(4) + (1−w7)·D', 1, 10)                  # D0(4) is not clamped here
S_recall = S·(1 + e^w8·(11−D)·S^(−w9)·(e^(w10·(1−R)) − 1)·m),   m = w15 (Hard), 1 (Good), w16 (Easy)
S_lapse  = min(S / e^(w17·w18), w11·D^(−w12)·((S+1)^w13 − 1)·e^(w14·(1−R)))
S_short  = S·e^(w17·(G−3+w18))·S^(−w19)                         # same-day answers; for G ≥ 2 result ≥ S
S is clamped to [0.001, 36500].

Default w = [0.212, 1.2931, 2.3065, 8.2956, 6.4133, 0.8334, 3.0194, 0.001, 1.8722, 0.1666,
             0.796, 1.4835, 0.0614, 0.2629, 1.6483, 0.6014, 1.8729, 0.5425, 0.0912, 0.0658, 0.1542]
```

**Review intervals:**
1. Compute `iv(G) = round(I(desiredRetention, S_next(G)))`, clamped to `[1, maxInterval]`.
2. Enforce ordering: `hard ≤ good`, `good ≥ hard + 1`, `easy ≥ good + 1`. The maximum interval is a strict limit: an interval that ordering pushes past it is cut back to it, so intervals can tie at the maximum.
3. Apply fuzz (§5.5), then the load balancer (§5.6).

**Conformance:** the C# implementation must reproduce a set of test vectors generated from the reference implementation, `ts-fsrs` 5.4.2 (FSRS-6). Each vector is a review sequence with the expected S, D and interval. S and D must match to 4 decimal places or a relative error of 1e-6, whichever is looser, and intervals must match exactly. The one exception is the maximum interval: `ts-fsrs` can exceed it by 1–2 days when it enforces ordering, so its intervals are capped at the maximum before comparing. If these formulas and the reference disagree, the reference wins and this section is corrected ([ADR-0005](adr/0005-fsrs-6-in-csharp.md)). No official .NET FSRS library exists, so this suite is the guard against porting errors.

**FSRS-7** exists upstream and is the default in `ts-fsrs` 6.x. PromptCards stays on FSRS-6, matching Anki, until Anki adopts a newer model.

### 5.5 Fuzz

Fuzz uses Anki's exact rules:
- Intervals under 2.5 days are not fuzzed.
- Otherwise `delta = 1 + 0.15·span(2.5–7) + 0.10·span(7–20) + 0.05·span(20–∞)`, where `span` is how many of the interval's days fall in that band.
- `[lo, hi] = round(iv ± delta)`, clamped to `[min, maxInterval]`. If `lo == hi` and `2 < hi < max`, then `hi += 1`.
- `fuzzed = floor(lo + f·(1 + hi − lo))`. The random fraction `f ∈ [0,1)` is seeded deterministically from `(promptId, reps)`.
- **Seed:** hash the 16 bytes of `promptId` followed by `reps` as a 4-byte integer (both big-endian) with SHA-256. `f` is the top 53 bits of the hash divided by 2^53. `reps` is the value before the answer, so all four ratings share one `f`.
- The same inputs therefore always give the same interval. The study pack depends on this (§6).
- Intraday learning delays get no fuzz.

### 5.6 Load balancer

Anki's load balancer is **on** for intervals ≤ 90 days, measured before fuzz. Longer intervals get plain fuzz. It picks a day within the fuzz range by seeded weighted sampling:

```
weight(day) = 1                                                     if nothing is due that day
            = (1/dueCount)^2.15 · (1/interval)^3 · siblingModifier    otherwise
```

- `interval` is the candidate day's own interval, so among equally busy days the earlier ones are more likely.
- `siblingModifier` is 1e-6 on a day where a sibling is due, rising 0.2, 0.4 … up to 1.0 at ±5 days. With several siblings, their modifiers multiply.
- The seed is the same as fuzz: the chosen day is the first whose running total of weights exceeds `f · total weight`.
- `dueCount` is read from the user's current schedule at answer time. It covers the whole schedule, not one preset as in Anki: every Review and interday learning prompt that isn't suspended or in Trash.
- Siblings count only when the preset's "bury review siblings" is on, as in Anki, and only if they are due after the day of the answer.

### 5.7 Building the queue

The server builds the queue for a selected deck and its subdecks:

1. **Limits:** remaining new = `min(newPerDay − newDoneToday)` along the deck and its studied ancestors. Remaining reviews are computed the same way. Interday learning counts against the review limit. New prompts also count against the review limit unless "ignore review limit" is set.
   - A deck's done counts include its subdecks. New prompts done today use up review slots too, unless "ignore review limit" is set.
   - Decks above the selected one don't limit it. Intraday learning has no limit.
2. **Gather:** interday learning first, then reviews (due ≤ today), then new prompts. This is Anki's order: when the review limit is tight, a backlog of reviews can't push out prompts still being learned.
   - Interday learning and reviews are taken by due day, then in a random order that stays the same all day (seeded as in §5.5, with the day number in place of `reps`). New prompts are taken by position, then ordinal.
   - Suspended prompts, buried prompts and prompts in Trash are skipped.
   - Sibling burying: once a prompt from a card is gathered, its siblings of the buried kinds are buried until tomorrow. Whatever is gathered first wins.
   - A prompt in intraday learning also buries its siblings, but is never buried itself.
   - An answer buries the card's other prompts of the buried kinds until tomorrow, so they don't come back when a pack is rebuilt the same day. This is worked out from today's answers, not stored in `buriedUntil`, so undoing the answer brings them back.
   - A prompt left out because of burying doesn't use up a limit, and one left out because of a limit doesn't bury its siblings.
3. **Order:** interday learning is mixed with reviews, then new prompts are mixed with that. "Mix" interleaves evenly. The selected deck's preset decides both mixes.
4. **Intraday learning** is a separate list sorted by due time. Its prompts are shown as soon as they are due, ahead of the main queue. When nothing else is left, they are shown up to 20 minutes early. The server returns both lists, and the client applies this rule. A step left unfinished on an earlier day stays in this list.
5. **Counts shown:**
   - New = new prompts in the main queue;
   - Learning = intraday prompts due within the learn-ahead limit + interday learning in the main queue;
   - Review = reviews in the main queue.

### 5.8 Manual scheduling actions

Each action below writes a `manual` review event.

| Action | Effect |
|---|---|
| Suspend / unsuspend | Sets or clears the suspended flag |
| Bury / unbury | Prompt or whole card, until the next day start, or until unburied |
| Forget | Back to New at the end of the queue. The content version stays the same. |
| Set due date | `0` = today, `3` = in 3 days, `1-7` = random in a range, drawn separately for each prompt |
| Reposition new prompts | Moves them to the front or the end of the new queue, in the order given. Prompts that aren't New are left alone. |
| Flag | Sets the flag colour, 0–7 |

- **Each action changes only its own part.** Forget and set due date keep the suspended, buried and flag state, as a reset does (§4.4).
- **Set due date moves the prompt to Review.** A Review prompt keeps its interval. Any other prompt gets the number of days as its interval, at least 1.
- **A New prompt given a due date** starts with the stability and difficulty of a first Good answer, counted from that moment ([ADR-0005](adr/0005-fsrs-6-in-csharp.md)). Its reps stay 0.
- **Siblings share a position** in the new queue when their card is forgotten or repositioned.
- **No event** is written for a prompt the action doesn't change.
- **Unbury** doesn't bring back siblings of a prompt answered today (§5.7). Only undoing the answer does.

---

## 6. Studying, online and offline

### 6.1 Study packs

Every study session, online or offline, works from a **study pack**. A pack is a server-built snapshot that contains **every outcome already computed**, so clients never need the scheduler ([ADR-0003](adr/0003-centralised-scheduler-and-study-packs.md)).

```
GET /api/study/pack?deckId=…&days=1..7     →       // days defaults to 1
{
  packs: [ {                        // one per study day, today first
    packId, generatedAt, studyDay, expiresAt (next day start),
    counts: { new, learning, review },
    queue: [ PackItem … ]           // main queue, in study order
    learning: [ PackItem … ]        // intraday learning, by dueAt
  } … ],
  prompts: [ {                      // every prompt in the packs, once
    promptId, cardId, contentVersion,
    html: { question, answer }, media: [ { id, url (signed, 24 h) } ]
  } … ]
}
PackItem = {
  promptId, kind: "new" | "learning" | "review", dueAt?,
  outcomes: { again: Outcome, hard: Outcome, good: Outcome, easy: Outcome }
}
Outcome = {
  label: "10m" | "3d" | …, result: "learning" | "review",
  delaySeconds | dueDay,
  next?: { again…easy }             // precomputed only when the result stays in intraday learning
}
```

- **Shape:** it's the same for one day and for several. Outcomes are in each pack, because they depend on the day. Values that don't apply are left out.
- **Kind:** relearning counts as `learning`, as in the counts.
- **Result:** `learning` with `delaySeconds` stays in today's session. `learning` with `dueDay` is a step that crosses the day start.
- **Labels** follow Anki's buttons: whole seconds, minutes and days, and hours, months and years with at most one decimal, such as `10m`, `1.5h`, `3d`, `1.2mo` and `2.5y`. A year is 365 days and a month is a twelfth of that.
- **When outcomes assume the answer is given:** at the time the pack is built, or at the day start for a later day. Each further answer is assumed to come when the prompt falls due.
- **Outcome tree:** an outcome that keeps the prompt in intraday learning (Again, Hard, or Good before the last step) carries the next level of outcomes, down to **depth 3**, so three answers in a row have labels. Deeper than that, the client shows the buttons without interval labels and still records the answer. The prompt then leaves the session until the client gets fresh outcomes from the server.
- **Errors:** a deck that doesn't exist, is in Trash or belongs to another user gives 404, and `days` outside 1–7 gives 400.
- **Media URLs** are for downloading images together with the pack, so later days' packs don't get longer ones. Media that no longer exists is left out.
- **Pack size:** a pack for today holds at most today's limits, roughly 220 items plus their outcome trees. For a typical deck this is under 2 MB without images. Images are downloaded separately and cached.
- **"Download for offline"** on iOS also fetches packs for the next N days. The default is 3 and the maximum is 7. Each day's pack is computed for that day, so labels stay correct when the user studies on that day.
  - A later day's pack assumes nothing has been studied since it was built. It holds everything in the earlier days' packs, plus its own day's batch of reviews and new prompts. The daily limits apply to each batch, so after a skipped day a pack can exceed them.
  - A prompt that is buried, left out by a limit or hidden by a sibling can join the next day's batch. Batches follow each other in the queue, oldest first.
  - The client skips prompts it has answered since the pack was built. They come back after the next sync.

### 6.2 Answer events

```
POST /api/study/answers       [ { clientEventId (UUID), promptId, contentVersion,
                                  rating: again | hard | good | easy,
                                  answeredAt, durationMs, deviceId } … ]        // 1 to 100
→ [ { clientEventId, status: applied | duplicate | stale | deleted | invalid,
      newOutcomes?, error?: { code, message } } … ]
```

- **One at a time:** answers are applied in the order sent, each in its own transaction. If one fails because something else changed the same data (409), those before it stay applied. The client sends the batch again, and they come back as `duplicate`.
- **Invalid:** an answer with a missing or impossible value, such as an unknown rating, or one that would give an impossible schedule, changes nothing, and `error` says why. The others are still applied, so one bad answer can't block an outbox.
- **Fresh outcomes** come with an applied answer only while the prompt stays in today's session: in intraday learning and not suspended. They assume the next answer comes when the prompt falls due.

- **Online:** the client posts each answer straight away. The response carries fresh outcomes for that prompt, so labels are always exact.
- **Offline:** answers wait in a local outbox (IndexedDB on web, SQLite on iOS) and are posted in order when the connection returns.
- **Idempotent:** a repeated `clientEventId` is a no-op.
- **Stale:** if the content version changed meanwhile (the card was edited and reset, for example by MCP), the answer is saved as a `stale` event and not applied. If the prompt is in Trash or no longer exists, the answer is dropped (`deleted`).
- **The server is authoritative.** It re-runs the scheduler with the real `answeredAt`. Its result wins, even when it differs slightly from the label the user saw offline. This can happen on a different day, or when load balancing changed.
- **Ordering and clock skew:**
  - `answeredAt` is clamped to no later than the receive time.
  - An event older than the prompt's latest applied event (two devices studied the same prompt offline) is inserted in time order. The prompt's state is then recomputed from that point forward, using the stored events. Both reviews are kept, as in Anki.
  - The replay rewrites the stored states before and after each later event. Ratings, times, durations and content versions never change.
  - Manual events are replayed by their recorded effect, so a random due date isn't drawn again. Only what the event changed is repeated. A new due date keeps the replayed memory state, last review and counters, and also the interval of a prompt in Review. A new queue position, including one from forgetting a prompt that was already New, applies only if the prompt is still New.
  - An event's kind (learn, review, relearn) also stays as recorded. Its state before says which phase the replayed answer was given in.
  - The replay uses the current preset and due counts.
- **Leeches:** when an answer makes the prompt a leech (§5.3), its card is tagged `leech` and the prompt is suspended, or only tagged, as the preset says. A late answer can also turn a later lapse into a leech.
- **Daily limits:** limits are enforced when packs are built. Offline answers are always accepted, even if they push past a limit.

### 6.3 Study screen

| Element | Behaviour |
|---|---|
| Header | Deck name, counts (New · Learning · Review), progress bar |
| Card | Question HTML. Space, Enter or a tap shows the answer. |
| Buttons | Again · Hard · Good · Easy, with labels. Keys `1–4`; Space or Enter = Good. On iOS, buttons plus swipe gestures: left = Again, right = Good. Each swipe gives haptic feedback, and gestures can be switched off in Settings. |
| Actions | Edit (`E`), Undo (`Ctrl/⌘+Z`), Flag (`Ctrl/⌘+1..7`), Bury (`-`), Suspend (`@`), Card info (`I`), back to deck (`S`) |
| Timer | Answer time is recorded and capped at 60 s. The on-screen timer is off by default. |
| Offline badge | Shows the outbox count. Edit is disabled while offline. |
| Edit during review | Saving an edit that resets the prompt removes it from today's pack. It comes back as a New prompt in a later pack. |

### 6.4 Undo

- **Never sent:** the answer is removed from the outbox.
- **Sent, even if no response came back:** the undo is added to the outbox after the answer, and sent as `POST /api/study/answers/{clientEventId}/undo`. It is allowed only if this is the prompt's latest event, manual actions and resets included; otherwise it gives 409. The server deletes the event and restores the stored state from before it. If the answer added the `leech` tag, the tag is removed too. A `stale` event is only deleted. Undoing an event the server doesn't have succeeds and does nothing.
- In both cases, the item goes back to the front of the queue.
- Undo works across several steps, back to the start of the session.

---

## 7. MCP interface

### 7.1 Transport and auth

- **Transport:** a remote MCP server over Streamable HTTP at `/mcp`, built with the official MCP C# SDK (`ModelContextProtocol.AspNetCore`).
- **Sign-in:** OAuth 2.1 with the shared Entra External ID tenant. The MCP client acts **as the signed-in user** and sees only that user's data.
- **OAuth façade in `platform`:** MCP clients expect either Dynamic Client Registration or Client ID Metadata Documents, and Entra External ID supports neither. A shared MCP OAuth façade, owned and provisioned by the `platform` repo and also used by TaskHive, fills the gap. It registers MCP clients, delegates the user's login to the shared Entra tenant, and issues tokens that the PromptCards API accepts for `/mcp`. PromptCards only validates those tokens and registers itself as a protected resource. The façade's design belongs to a `platform` ADR, and the MCP epic is blocked until it exists.
- **Audit:** every write is recorded in the audit log with the MCP client's id and name, and shown in the Activity screen.
- **Connected apps:** the user can list MCP clients and revoke any of them from Settings.
- **Rate limits:** 60 tool calls per minute per user.
- **Batch size:** at most 100 cards per call.

### 7.2 Concepts exposed to the AI

- Tools work with **cards** (type + fields) and report progress per **prompt**.
- The server's description includes the card types, the cloze syntax and the reset rule. The AI should know that editing content restarts learning.

### 7.3 Tools

| Tool | Hint | Input | Output / behaviour |
|---|---|---|---|
| `list_decks` | read-only | — | Deck tree with ids, preset names and counts (new, learning, due, total) |
| `create_deck` | — | name (`A::B` creates parents), presetId? | The deck |
| `update_deck` | — | deckId, name?, parentId?, presetId?, description? | The deck. Never resets prompts. |
| `delete_deck` | destructive | deckId | Moves the deck, its subdecks and their cards to Trash. Returns the counts. |
| `search_cards` | read-only | query? (text), deckId?, tags? (≤ 5), type?, state? (new, learning, review, suspended, leech), addedSince?, cursor?, limit ≤ 100 | Cards with fields, tags, deck and a per-prompt state summary |
| `get_card` | read-only | cardId | Full card: fields, tags, deck, rendered prompts, and each prompt's state |
| `add_cards` | — | cards: [{ deck (id or path), type, fields, tags? }] ≤ 100 | Per item: `created` (card id + prompt ids), `duplicate` (existing card id), or `invalid` (reason, e.g. a cloze card with no cloze) |
| `update_cards` | — | updates: [{ cardId, fields? (replace), type?, tags? (replace), addTags?, removeTags?, deck?, expectedUpdatedAt? }] ≤ 100 | Per item: the updated card, **`resetPrompts`** (ids and ordinals restarted by §4.4), `createdPrompts`, `removedPrompts`, or `conflict` if `expectedUpdatedAt` doesn't match |
| `delete_cards` | destructive | cardIds ≤ 100 | Moves them to Trash. Returns the ids and the restore deadline. |
| `restore_cards` | — | cardIds | Restores cards from Trash |
| `upload_image` | — | base64 data (≤ 5 MB) **or** an https URL, plus a filename | `{ mediaId, markdown: "![](media:…)" }`. URL fetches are SSRF-guarded, public addresses only. |
| `suspend_cards` | — | cardIds, suspended: bool | Suspends or unsuspends all of their prompts |
| `get_progress` | read-only | scope: { deckId? \| tag? \| all }, periodDays = 30 | See below |
| `get_card_progress` | read-only | cardId | Per prompt: state, due, interval, S, D, current R, reps, lapses, content version, and the current version's review history (date, rating, interval, time) |
| `find_struggling_cards` | read-only | scope, by: `lapses` \| `low_retrievability` \| `leech` \| `slow`, limit ≤ 50 | Cards with their metrics. Lets the AI suggest rewriting weak cards. |
| `get_review_history` | read-only | scope, from, to, limit | Review events (prompt, card, rating, interval, time) |

**`get_progress` output:**
- counts by state: new, learning, young, mature, suspended, leech;
- due today and overdue;
- 30-day forecast of due counts;
- reviews per day and time spent per day over the period;
- **true retention** for young and mature prompts (first answer of the day; Again counts as a fail);
- average retrievability, and estimated known prompts (Σ R);
- current study streak (days) and the longest streak;
- prompts added and learned in the period.

These are the same numbers the Stats screen shows (§8.2).

**Not exposed over MCP:** answering reviews, reading or changing presets, and emptying Trash.

### 7.4 MCP resources and prompts

- **Resource:** `promptcards://guide`, a short authoring guide covering card types, the cloze syntax, the Markdown subset and good card-writing rules (one fact per card, minimum information).
- **MCP prompts (templates):** `create_cards_from_text` (turn pasted material into cards) and `improve_struggling_cards`.

---

## 8. Clients

### 8.1 Screens (web and iOS unless noted)

| Screen | Contents |
|---|---|
| Decks | Tree with New / Learning / Due counts, collapse, add deck, gear menu (rename, move, options, delete). Options picks the deck's preset and edits it. The iOS app offers "Download for offline" here. |
| Deck overview | Counts, description, Study now, options, unbury (the deck and its subdecks) |
| Study | §6.3 |
| Add / Edit card | §4.3. Shows the reset warning before saving. |
| Browse (web full, iOS simple) | Table of cards or prompts. Search bar and sidebar filters for deck, tag, type, state and flag. Sortable columns: created, updated, due, interval, lapses, S, D, R. Bulk actions: move deck, tags, suspend, flag, forget, reposition, set due, delete. |
| Stats | §8.2 |
| Activity | Audit log of content changes, filterable by actor (you, or each MCP client), with links to the cards |
| Trash | Deleted cards and decks with days left. Restore, or delete permanently. |
| Settings | Time zone, day-start hour, theme (system, light, dark), presets editor, connected MCP clients (revoke), account |

**Browse search syntax** is a practical subset of Anki's:
- plain text across fields, as a case-insensitive part of any field;
- `"a phrase"` in quotes, also after a filter, as in `deck:"My deck"`. Inside quotes, `\"` and `\\` stand for `"` and `\`;
- `deck:`, `tag:` (subtags included), `type:`;
- `is:new|learn|review|due|suspended|buried|leech`, `flag:N`;
- `prop:ivl|due|lapses|reps|s|d|r` with comparisons;
- `added:N`, `edited:N`, `rated:N[:rating]`;
- `-` for NOT, `or`, and parentheses.

The server parses a query into a filter tree, and MCP's `search_cards` uses the same filter model.

**How a query is read:**
- **One prompt must match the whole query**, as in Anki. A list of cards shows each card with at least one matching prompt. An empty query matches everything.
- **Order:** `-` binds first, then a space (AND), then `or`, in any case. There are no wildcards and no `and`.
- **`deck:`** takes the full path from the top level and includes subdecks. A deck or tag that doesn't exist matches nothing. Case is ignored in names.
- **`type:`** is `basic`, `basicReverse`, `basicOptionalReverse` or `cloze`.
- **`is:learn`** includes relearning, as in the counts (§6.1). `is:review` doesn't.
- **`is:due`** means due before the next day start, and not New, suspended or buried. `is:buried` covers only prompts buried by hand, because siblings of a prompt answered today aren't stored as buried (§5.7). `is:leech` means the card has the `leech` tag.
- **`prop:`** takes `=`, `!=`, `<`, `<=`, `>` or `>=`. `due` is in study days from today, so `prop:due<0` is overdue. D is 1–10 and R is 0–1. A prompt without a value, such as the stability of a New one, never matches, so `-prop:s>5` includes it.
- **`added:`, `edited:` and `rated:`** cover the last N study days, where 1 is today. `rated:` counts answers that were applied, with a rating from 1 (Again) to 4 (Easy).
- **Errors** have a message and a position, counted in characters from 0. An unknown filter such as `dekc:x` is an error, so text with a colon needs quotes.
- **Limits:** 1,000 characters and 10 terms, of which at most 5 are `rated:`. SQL Server can't plan much larger queries.

### 8.2 Statistics

Scope: a deck or the whole collection. Ranges: 1 month, 1 year, all time.

- Today summary
- Future due (forecast)
- Calendar heatmap
- Reviews: counts and time, split into learning, young, mature and relearning
- Prompt counts by state
- Interval distribution
- Stability, difficulty and retrievability distributions
- True retention table
- Answer button distribution
- Hourly breakdown
- Added per day
- **Card info:** each prompt's state and full history, including older content versions, shown greyed out.

### 8.3 Platform notes

- **Web:** React + TypeScript (Vite) with Material UI, installable PWA ([ADR-0012](adr/0012-web-app.md)).
  - Cards are shown with the same renderer as on iOS, `web/src/card-renderer` ([ADR-0004](adr/0004-server-side-rendering-and-reset-rule.md)).
  - A service worker caches the app shell, including the math fonts, and media. A new version waits until the user reloads.
  - The API client's types are generated from the committed OpenAPI document, `openapi/v1.json`. CI fails if either is out of date.
  - IndexedDB holds packs and the outbox.
  - Offline study only works for decks already opened while online.
  - Hosted on Azure Static Web Apps (Free). CI deploys it on merge to `main`, and each PR gets a preview that shows only the sign-in page.
  - Unknown paths return `index.html`. Hashed files in `/assets/` are cached for a year. Everything else, including the service worker, is revalidated on each use.
- **iOS:** SwiftUI, iPhone only.
  - Card HTML is shown in `WKWebView` with the shared CSS, KaTeX and highlight bundle, copied into the app at build time. The bundle needs iOS 17.5 or later.
  - SQLite (GRDB) or SwiftData holds packs and the outbox.
  - MSAL for Entra External ID.
  - Background refresh downloads packs shortly after the day starts.
- **Both clients** use only the REST API (§9.2). Neither contains scheduling logic.

---

## 9. Architecture and non-functional requirements

### 9.1 Components

```
 React web (SWA) ──┐
 Swift iOS app ────┼── HTTPS ──► PromptCards API (.NET 11, container app, scale to zero)
 MCP clients ──────┘              ├─ REST /api/*          (clients)
 (Claude, …)                      ├─ MCP  /mcp            (AI clients; layer over the same commands and queries)
                                  ├─ Commands and queries (cards, decks, study, stats; permissions checked here once)
                                  ├─ PromptCards.Scheduling (pure FSRS-6 + steps + fuzz + load balancer)
                                  └─ EF Core ─► Azure SQL (serverless)
                                     Blob Storage (media)  ◄─ signed URLs
                                     Service Bus queue (integration events between modules; a message wakes the API)
 MCP clients ── sign in via ──► platform MCP OAuth façade ──► shared Entra External ID tenant
 PromptCards Jobs (Container Apps Jobs): nightly purge of Trash > 30 days, audit > 1 year and media unreferenced > 30 days, (later) FSRS optimiser; manual EF Core migrations
```

The solution is a modular monolith ([ADR-0002](adr/0002-modular-monolith.md)). Each module has its own `Domain`, `Application`, `Infrastructure` and `Contracts` projects, and modules reach each other only through `Contracts`:
- **Learning**: decks, presets, cards, tags, prompts, review events, study packs, Card info, Trash and audit
- **Stats**: the statistics in §8.2 except Card info. It reads Learning through providers in `Learning.Contracts`.
- **Media**: media records, Blob Storage and signed URLs
- **Identity**: users and registered MCP clients

Use cases are commands and queries sent through Mediator. Their messages are in `Contracts` and their handlers in `Application`, and a pipeline behavior in the API saves after each successful command ([ADR-0010](adr/0010-commands-and-queries-through-mediator.md)). Handlers never send through Mediator: they use LINQ, or a provider from another module's `Contracts`.

When one module must react to a change in another, the change is published as an integration event through a Service Bus queue, and the other module handles it with eventual consistency ([ADR-0007](adr/0007-service-bus-integration-events.md)). The first is `UserCreated`: Identity publishes it, and Learning creates the user's default deck and preset. A module can also handle its own events: Learning writes audit entries from `CardCreated`, `CardUpdated` and `CardDeleted`.

`PromptCards.Messaging` carries the events ([ADR-0008](adr/0008-outbox-publisher-and-consumer.md)):
- **Outbox:** a module's domain events are mapped to integration events and saved in its outbox table with the change that raised them. A payload too large for a message stays there, and the consumer reads it from the row.
- **Publisher:** the API sends unsent rows when it starts and right after a save. It retries every 30 seconds while sending fails, and doesn't poll the database otherwise.
- **Consumer:** the API reads the queue and passes each message to every handler registered for its type. The message is completed only when all of them have succeeded.
- **Inbox:** each consuming module records the messages it has handled, so a redelivered message has no second effect.

The shared projects are `PromptCards.SharedKernel`, `PromptCards.Scheduling` (no dependencies) and `PromptCards.Messaging` (depends only on SharedKernel; used only by the modules' `Infrastructure` and the API). The hosts are `PromptCards.Api` and `PromptCards.Jobs`.

### 9.2 REST API outline

The API publishes an OpenAPI 3.1 spec. Endpoints are JSON, compressed with Brotli or gzip when the client accepts it, require a bearer token (Entra External ID) and are scoped to the caller.

| Resource | Endpoints |
|---|---|
| Me | `GET /api/me`, `PATCH /api/me` (time zone) |
| Decks | `GET/POST /api/decks`, `PATCH/DELETE /api/decks/{id}`, `POST /api/decks/{id}/unbury` |
| Presets | `GET/POST /api/presets`, `PATCH/DELETE /api/presets/{id}` |
| Cards | `GET /api/cards?q=…`, `POST /api/cards` (batch), `GET/PATCH/DELETE /api/cards/{id}`, `POST /api/cards/preview` (renders and reports which prompts would reset) |
| Prompts | `POST /api/prompts/actions` (suspend, unsuspend, bury, unbury, forget, set due, reposition, flag) |
| Study | `GET /api/study/pack`, `POST /api/study/answers`, `POST /api/study/answers/{id}/undo` |
| Media | `POST /api/media`, `GET /api/media/{id}` (redirects to a signed URL) |
| Stats | `GET /api/stats?scope=…&range=…`, `GET /api/cards/{id}/progress` |
| Trash, Activity | `GET /api/trash`, `POST /api/trash/restore`, `DELETE /api/trash/{id}`, `GET /api/activity` |
| MCP clients | `GET /api/mcp-clients`, `DELETE /api/mcp-clients/{id}` |

**Errors** are problem details with a `code`: 400 for invalid input, 404 for something that doesn't exist, is in Trash or belongs to another user, and 409 when something else changed the data first. A request whose JSON can't be read as the expected shape, including a null inside a list, gets a 400 without a code. A reference inside a request, such as an unknown `deckId`, is invalid input, so it gives 400.

**Decks:**
- **List** returns every deck with its `parentId`, a parent always before its subdecks and siblings by name. It isn't nested, so there's no limit on depth.
- **Counts** are for studying that deck today, subdecks included, as in §5.7: `new`, `learning` and `due` (reviews). `total` is every prompt outside Trash, suspended ones included. `buried` is how many of those are buried by hand (§5.8). Siblings hidden by today's answers (§5.7) aren't in it.
- **Create** takes a name or a path such as `A::B`. Parents that don't exist are created with the Default preset; the preset and description sent are for the last deck. Without a preset, a deck gets the Default one. The answer is 201 with the id.
- **Update** changes only what is sent: name, parent, preset or description. A `parentId` of null moves the deck to the top level, and an empty description clears it. A deck can't be moved into itself or its subdecks. It never resets a prompt.
- **Delete** answers 200 with the number of decks and cards moved to Trash.
- **Unbury** releases every prompt counted in `buried`, subdecks included, and writes a `manual` review event for each. It answers 204.
- **Names:** one that a sibling already has, ignoring case, gives 409.
- **Audit:** every write adds one entry per deck. Deleting a deck records how many cards went with each deck, and adds no entries for the cards. Presets aren't audited, because they are settings rather than content.

**Presets:**
- **List** returns every preset with all its options, Default first and then by name.
- **Create** takes a name and any of the options. Options that aren't sent get the defaults of §5.2. The answer is 201 with the id.
- **Update** changes only what is sent.

**Cards:**
- **Search** is `GET /api/cards?q=…&mode=…&sort=…&direction=…&cursor=…&limit=…`, with the syntax of §8.1. It answers `{ items, nextCursor }`.
  - `mode` is `cards` (the default) or `prompts`. Each item is a card with its fields, tags and prompts: all of them in `cards` mode, and in `prompts` mode the one prompt the item stands for. A prompt has its state, due date, interval, reps, lapses, S, D, current R and overrides, but not its HTML.
  - `sort` is `created` (the default), `updated`, `due`, `interval`, `lapses`, `stability`, `difficulty` or `retrievability`, and `direction` is `desc` (the default) or `asc`. Prompts without a value come last either way. In `cards` mode, ascending uses the lowest value among the card's matching prompts, and descending the highest.
  - `limit` is 1–100, 50 by default. `nextCursor` is null on the last page. A cursor works only with the same mode, sort and direction. Every page counts days and R from the time of the first one.
  - The codes are `search.invalid-query`, which comes with a `position`, `search.query-too-long`, `search.unknown-mode`, `search.unknown-sort`, `search.unknown-direction`, `search.limit-out-of-range` and `search.invalid-cursor`.
- **Create** takes 1–100 cards and answers 200 with one result per card, in the same order: `created` (card id, prompt ids and ordinals), `duplicate` (the existing card's id) or `invalid` (a code and message).
- **Types** are `basic`, `basicReverse`, `basicOptionalReverse` and `cloze`.
- **Update** changes only what is sent: deck, type, fields or tags. `fields` and `tags` each replace the whole set. The response has the new `updatedAt`, `resetPrompts`, `createdPrompts` and `removedPrompts`. An edit that would duplicate another card is refused with 409. If `expectedUpdatedAt` is sent and doesn't match, the answer is 409 and nothing is saved. Prompts are rendered again only when the type or fields are sent. An update that changes nothing leaves `updatedAt` alone and isn't audited.
- **Preview** takes a type and fields, and the card's id when it already exists. It returns each prompt's HTML and whether saving would create, reset or keep it, the ordinals that would be removed, and `duplicateOf`: the id of another card that matches, or null.
- **Audit:** every write adds one entry per card, with what was there before and after. An update lists only what changed. The entry is written from an event, so it appears shortly after the write, not within it.

**Prompt actions** (§5.8):

```
POST /api/prompts/actions
{ action: suspend | unsuspend | bury | unbury | forget | setDue | reposition | flag,
  promptIds?: [UUID], cardIds?: [UUID],     // 1 to 1,000 together
  due?: "0" | "3" | "1-7",                  // for setDue
  position?: front | end,                   // for reposition
  flag?: 0–7 }                              // for flag
→ { changedPromptIds: [UUID] }
```

- A card id means all its prompts.
- The whole request is one transaction.
- Ids that don't exist, are in Trash or belong to another user are skipped, so one deleted card doesn't block a bulk action.
- The codes are `prompts.batch-size`, `prompts.unknown-action`, `prompts.unknown-position`, `prompt.invalid-due` and `prompt.flag-out-of-range`.
- **Audit:** none. The `manual` review events are the record.

**Media:**
- **Upload** takes one file, as the multipart field `file`. It answers 200 with the `id` and `markdown`, the `![](media:<id>)` snippet. A file the user already has gives the existing id. The codes are `media.size-out-of-range`, `media.unsupported-type`, `media.invalid-svg` and `media.quota-exceeded`.
- **Get** answers 302 to a signed URL that is valid for 15 minutes.

### 9.3 Data (Azure SQL, EF Core)

| Table | Notes |
|---|---|
| `Users` | In the `identity` schema. `Id` is the Entra object id and the `UserId` of every user-owned row. `DisplayName`, `TimeZone` (IANA name), `DayStartHour` |
| `Decks` | `UserId`, `ParentId`, `Name` (unique among siblings outside Trash), `Description`, `PresetId`, `IsDefault` (one per user), `CreatedAt`, `DeletedAt` |
| `Presets` | `UserId`, `Name`, `OptionsJson`, `FsrsParams` (21 floats), `DesiredRetention`, `IsDefault` (one per user) |
| `Cards` | `UserId`, `DeckId`, `Type`, `FieldsJson`, `FirstFieldHash` (SHA-256 of the normalised first field, for duplicates; index `(UserId, Type, FirstFieldHash)`, unique outside Trash), `SearchText` (the fields as plain text, for search), `Source`, `CreatedAt`, `UpdatedAt`, `DeletedAt`, `RowVersion` |
| `CardTags` | `(CardId, Tag)`, `UserId` |
| `Prompts` | `Id` (GUID, part of the fuzz seed, §5.5), `CardId`, `UserId`, `Ordinal`, `ContentVersion`, `QuestionHtml`, `AnswerHtml`, scheduling columns (§5.1), `RowVersion`. Index `(UserId, Suspended, State, DueAt)`. |
| `ReviewEvents` | `UserId`, `PromptId`, `ContentVersion`, `Kind` (learn, review, relearn, manual, reset, stale), `Reason` (`content-edit`, or `leech` when the answer added the tag), `Rating`, `AnsweredAt`, `ReceivedAt`, `DurationMs`, `DeviceId`, `ClientEventId` (unique per user), `StateBeforeJson`, `StateAfterJson` (§5.1 state, overrides included; null for stale events). Index `(PromptId, AnsweredAt)`. |
| `Media` | In the `media` schema. `UserId`, `Sha256` (unique per user), `Mime`, `Size`, `BlobPath`, `CreatedAt`, `UnreferencedSince` (null while a prompt shows it) |
| `AuditEntries` | `UserId`, `ActorType`, `ActorId`, `ActorName`, `Action`, `EntityType`, `EntityId`, `DiffJson`, `At` |
| `McpClients` | In the `identity` schema. Registered OAuth clients per user: `UserId`, `ClientId` (unique per user), `Name`, `LastUsedAt`, `RevokedAt` |
| `OutboxMessages` | One per publishing module, in its schema. `Id` (UUIDv7, the message ID), `Type`, `Payload` (JSON), `UserId`, `OccurredAt`, `SentAt`, `Attempts` |
| `InboxMessages` | One per consuming module, in its schema. `(MessageId, Handler)`, `ProcessedAt` |

- **Tenancy:** every user-owned row carries `UserId`, and an EF Core global query filter enforces it. A query that runs without a user throws. Soft-deleted rows are filtered by default, and so are the prompts and tags of a card in Trash. See [ADR-0011](adr/0011-data-model.md).
- **Transactions:** one answer = one transaction (event insert + prompt update). One card save = one transaction (card, prompts, reset events, and the event its audit entry is written from). An integration event's outbox row commits with the change that raised it, and a handler's changes commit with its inbox row. Optimistic concurrency uses `RowVersion`.
- **Schemas and roles:** each module's DbContext uses its own schema and keeps its migrations history there (`learning.__EFMigrationsHistory`). The Jobs identity `id-promptcards-jobs` is `db_owner`, granted by platform, because it runs the migrations. Learning's first migration adds the API identity `id-promptcards-api` to `db_datareader` and `db_datawriter`, so the API can't change the schema.

### 9.4 Non-functional requirements

These follow the portfolio platform conventions in `../platform` and the TaskHive spec.

| Area | Requirement |
|---|---|
| Hosting | Azure, same subscription as the other portfolio apps. Own repo, own resource group `rg-promptcards`, own Terraform. The API and Jobs run as container apps in the shared Container Apps environment (platform ADR-0004, proposed). The API scales to zero (`minReplicas = 0`, `maxReplicas = 1`) and is woken by an HTTP request or a message in the integration events queue. Images are kept in GHCR. See [ADR-0001](adr/0001-hosting-and-data-on-shared-platform.md). |
| Infrastructure as code | Terraform in `infra/main` only. It runs only in GitHub Actions with OIDC: plan on PRs, apply on merge to `main`. There's no bootstrap in this repo: the resource group, the Terraform state container (in platform's state account) and the CI identity come from platform's bootstrap (platform ADR-0007). Identifiers live in GitHub Actions secrets, because the repo's logs are public. See `infra/README.md`. |
| Region | EU: Poland Central, with West Europe where a service isn't available there |
| Identity | The shared Entra External ID tenant (platform ADR-0002). PromptCards has its own app registrations (API, web SPA and iOS public client) and its own user flow: email with password, or Apple, with sign-up off. The API validates the tokens itself and requires the `access_as_user` scope on every `/api/*` route. See [ADR-0009](adr/0009-identity-registrations-users-and-isolation.md). MCP clients sign in through the shared MCP OAuth façade in `platform` (§7.1). |
| Database | A free-tier Azure SQL serverless database on the shared platform server (platform ADR-0005), with `freeLimitExhaustionBehavior = BillOverUsage`, so overage is billed and the database stays online. Entra managed identity only (`Authentication=Active Directory Managed Identity`, connection string `ConnectionStrings__PromptCards`). Migrations run as a manually triggered Container Apps Job, which CI starts and waits for before it rolls out the API. If the job fails, the old revision keeps running, so migrations must stay backward compatible with it. The estimated load is about 23 of the 27.8 free vCore-hours a month ([ADR-0001](adr/0001-hosting-and-data-on-shared-platform.md)). Cold resume can take tens of seconds, which study packs hide for study but not for editing. |
| Messaging | One Azure Service Bus namespace (Basic) in `rg-promptcards` with one queue, `integration-events`. Entra managed identity only: SAS is off, and the API's identity has its roles on the queue alone. Expected cost is at most $0.05 a month. See [ADR-0007](adr/0007-service-bus-integration-events.md). |
| Media | Blob Storage (private), with short-lived signed URLs (15 minutes from `GET /api/media/{id}`, 24 h in packs). Account keys are off, so only user-delegation SAS works. CORS allows `GET` from any origin, because browsers send `Origin: null` after the redirect. Soft delete 7 days. The Jobs identity can write to the media container only. See [ADR-0013](adr/0013-media-storage-and-cleanup.md). |
| Secrets | Key Vault with RBAC, read through managed identity. No secrets in repos or Terraform state, except values the azurerm provider always stores in state: the Static Web App's deployment token, and the Service Bus namespace's SAS keys, the storage account's keys and Application Insights' instrumentation key, none of which work because key authentication is off. |
| .NET on Container Apps | The API persists its ASP.NET Core Data Protection keys to Blob Storage, wrapped by a Key Vault key, as platform ADR-0004 requires. Jobs doesn't use Data Protection. |
| Observability | Application Insights on the shared platform Log Analytics workspace, with Entra-only ingestion, 30-day retention and minimal logging. MCP tool calls are logged with their tool name and duration, and without card content. |
| Performance | Pack build ≤ 1 s at p95 for 10k cards / 100k prompts. Answer POST ≤ 200 ms at p95 when warm. Cold starts are accepted and hidden by packs. |
| Backups | Azure SQL point-in-time restore (7 days), plus Trash (30 days) for user-level mistakes |
| Transport | TLS 1.2+ |
| Repo | **Public.** Licence: MIT, like TaskHive. No secrets, personal data, or tenant, subscription or other cloud identifiers are committed. Those live in Key Vault or GitHub Actions variables. |
| Engineering rules | The platform `CLAUDE.md` applies: Jira PA (label `promptcards`), one PR per ticket, red-then-green commits, ADRs in `docs/adr/`. PromptCards is added to `platform/workspace.dsl`. |
| Localisation | English UI. Dates and times in the user's time zone. |

### 9.5 ADRs to write before implementation

1. In `platform`: the shared MCP OAuth façade (how it is designed and hosted, how tokens are issued, and how apps validate them).
2. Centralised scheduler with precomputed study packs, instead of client-side sync.
3. Server-side Markdown rendering and the content-hash reset rule.
4. FSRS-6 implemented in C# and validated by conformance vectors, rather than an FFI to `fsrs-rs`.

---

## 10. Out of scope (v1)

- Anki compatibility (`.apkg`, AnkiWeb sync)
- User-defined note types and templates, and custom CSS
- SM-2 scheduling, filtered decks and custom study
- Easy Days, the FSRS optimiser and the workload simulator
- Audio, TTS, type-in answers and image occlusion
- Deck sharing between users, a public deck library, and add-ons
- Real-time push of changes between open clients (clients refresh on their next pack or list fetch)
- Push or email reminders, and an Android app
- Import from Anki `.apkg`, and any reading or changing of presets over MCP

---

## 11. Open questions

None at the moment.

---

## 12. Decision log

Newest first.

| Date | Decision | Sections affected |
|---|---|---|
| 2027-01-02 | PA-238: search. One prompt must match the whole query. Quotes are supported, and an unknown filter is an error. Relearning counts as `is:learn` only. A card is sorted by its lowest matching value ascending and its highest descending. Text is searched in a new `SearchText` column (ADR-0011, amendment proposed). | §8.1, §9.2, §9.3 |
| 2027-01-01 | PA-236: the decks list, deck overview and preset editor. Unbury works on a whole deck, and the deck list says how many prompts are buried. The preset editor opens from a deck's options and from Settings. The web app uses TanStack Query (ADR-0012, amended). | §8.1, §9.2 |
| 2027-01-01 | PA-232: manual prompt actions, with unbury added. Set due date gives a New prompt the memory of a first Good answer (ADR-0005, amended). Reposition moves prompts to the front or the end instead of to a number. Forget and set due date keep the suspended, buried and flag state. Ids that can't be found are skipped. | §5.8, §6.2, §9.2 |
| 2027-01-01 | PA-554, ADR-0006 (amended): web E2E tests run on every PR against the whole stack in Docker, started by Testcontainers for Node. The browser's Entra requests are answered by the test, and the access token comes from a mock issuer, so the API validates a real token without the Entra tenant. | §8.3 |
| 2027-01-01 | PA-241: answer events and undo. Answers are applied one at a time, each in its own transaction. Malformed ones get the status `invalid`. Fresh outcomes are sent only while the prompt stays in today's session. Siblings of a prompt answered today are buried without storing it. Undo takes back the `leech` tag if the answer added it (ADR-0003 and ADR-0011, amended). | §5.7, §6.2, §6.4, §9.3 |
| 2027-01-01 | PA-235, ADR-0004 and ADR-0006 (amended): the shared card renderer has one source and two builds, one for the web app and a standalone folder for iOS. Math is KaTeX HTML with MathML. Code is highlighted only in a named, common language. Light and dark follow the page through CSS `light-dark()`, so iOS 17.5 is the minimum. Screenshots of the server's golden HTML are compared in Chromium and WebKit. | §4.2, §8.3 |
| 2027-01-01 | PA-239: the study pack contract. A download holds one pack per day and each prompt's HTML once. The load balancer counts the user's whole schedule, and avoids siblings' days only when the preset buries review siblings. Labels follow Anki's buttons. API responses are compressed, because packs for several days repeat their outcomes. | §5.6, §6.1, §9.2 |
| 2027-01-01 | PA-230: the Decks and Presets API. The deck list is flat, with parent ids. Its counts are today's study queue, with limits and burying applied. Deleting a deck takes its subdecks and cards with it, and is audited once per deck, not per card (ADR-0011, amended). The Default deck can't be deleted. Steps are written as `1m 10m 1d`, each at most 36,500 days. | §2, §4.5, §5.2, §9.2 |
| 2027-01-01 | PA-231, ADR-0013 (accepted): media upload, redirect and cleanup. The type comes from the file's bytes, and SVG is rebuilt from an allowlist. The 30 days before an unused file is deleted count from when it was last referenced, or uploaded, and Trash counts as a reference. Storage CORS allows `GET` from any origin. Handlers never send through Mediator and use a provider for another module's data (ADR-0010 amended). The nightly job may list the users who have media, the one query that crosses users. | §2, §4.2, §4.5, §9.1, §9.2, §9.3, §9.4 |
| 2026-12-31 | PA-234: the Cards API contract. Fields sent in an update replace the whole set. A prompt added by an edit goes to the end of the new queue, while reset prompts share the front. A reset event has the new content version. Duplicates are never allowed, by create or edit; cards in Trash don't count, and preview reports a duplicate (ADR-0011, amended). Data changed by someone else first gives 409 (ADR-0010, amended). Audit entries are written from events, in their own transaction, and events can be larger than a Service Bus message (ADR-0002, ADR-0008 and ADR-0011, amended). | §4.2, §4.4, §5.2, §7.3, §9.1, §9.2, §9.3 |
| 2026-12-28 | PA-229, ADR-0004 (amended): the answer side of a Cloze card shows only the filled-in text and Extra. Revealed text is marked. Braces inside a deletion are paired, unlike in Anki, so TeX works. Malformed clozes, missing fields and fields of another card type are rejected. Links keep only `http`, `https` and `mailto` targets. | §4.1, §4.2 |
| 2026-12-28 | PA-219: only the API can reach the Data Protection key ring and its wrapping key, because Jobs doesn't use them. Key authentication is off on the storage account and Application Insights, so their keys are accepted in Terraform state, where the provider always stores them. PA-348 connects the API to Application Insights. | §9.4 |
| 2026-12-28 | PA-228: CI deploys the web app to Static Web Apps, reading the deployment token at run time. PR previews can't sign in, because their hostnames aren't registered redirect URIs. Only hashed files are cached for long, so a new service worker is found at once. | §8.3 |
| 2026-12-28 | PA-226, ADR-0012 (accepted): the web app uses Material UI. The OpenAPI document is committed, and CI fails when it or the generated client is out of date. Sign-in is by redirect only, and an expired session returns to the sign-in page. A new version of the PWA waits for the user to reload. ADR-0006 is amended with a Playwright smoke test that fakes Entra and the API. | §8.3 |
| 2026-12-28 | PA-225, ADR-0011 (accepted): the data model. Default decks and presets are marked with `IsDefault`. Duplicates are found by a hash of the first field, because the text is too long to index. Review events carry a reason, and are deleted only by undo or with their prompt. Prompts and tags of a card in Trash are hidden. Preset options have allowed ranges. A sign-in name that is blank or over 256 characters is dropped. | §2, §5.2, §9.3 |
| 2026-12-27 | PA-265, ADR-0006 (accepted): five test layers. Unit tests sit next to the code they test, and one integration tests project calls the API image over HTTP. `PromptCards.Api.Tests` is folded into the other layers. Everything runs on every relevant PR except iOS E2E, because GitHub's macOS runners can't run the Docker stack. | §9.1, §9.4 |
| 2026-12-27 | PA-221, ADR-0010 (accepted): use cases are commands and queries sent through Mediator, as in Tempo, TaskHive and Meal Math. A pipeline behavior saves after each successful command. | §9.1 |
| 2026-12-27 | PA-221, ADR-0009 (accepted): a user's key is their Entra object id, so there's no separate `EntraObjectId` column. The time zone defaults to UTC, and `PATCH /api/me` changes it. The day-start hour is a whole hour from 0 to 23. The Default deck and preset appear shortly after the first sign-in, not within it. | §2, §5.1, §9.2, §9.3, §9.4 |
| 2026-12-27 | PA-211, ADR-0003 (accepted): packs for later days assume nothing has been studied, and each adds its own day's batch. Past depth 3, a prompt leaves the session until the client gets fresh outcomes. A replay rewrites the stored states, but never what happened. An undo goes through the outbox once the answer has been sent, so a lost response can't bring the answer back. | §2, §6.1, §6.2, §6.4 |
| 2026-12-27 | PA-212, ADR-0004 (accepted): the reset rule compares the old and new content rendered with the current renderer, so the content hash is no longer stored and renderer upgrades never reset a prompt. Whitespace inside code blocks counts as content. Raw HTML is shown as text instead of being stripped. Images load only from `media:` URLs. | §2, §4.2, §4.4, §9.3 |
| 2026-12-27 | PA-224: the queue gathers interday learning before reviews, as Anki's source does; the spec had it the other way round. A prompt in intraday learning buries its siblings. Added how done counts roll up, the random order that is stable within a day, which preset sets the mixes, and that the counts are what is in the queue. | §5.7 |
| 2026-12-27 | PA-540, ADR-0008 (accepted): `PromptCards.Messaging` holds the outbox, publisher, consumer and inbox. The publisher runs at start-up and after a save, and repeats only while something fails, so it never keeps an idle database awake. Events carry the user they belong to, and handlers run under that user. | §9.1, §9.3 |
| 2026-12-25 | PA-223: the fuzz fraction comes from SHA-256 of the prompt id and `reps`, because its output is the same on every .NET version. Prompt ids are GUIDs. In the load balancer, `interval` is the candidate day's interval, the modifiers of several siblings multiply, and the 90-day limit applies before fuzz, as in Anki. | §5.5, §5.6, §9.3 |
| 2026-12-25 | PA-539, ADR-0007 (accepted): modules react to each other's changes through integration events on a Service Bus queue (Basic, Entra only). A message wakes the API through a KEDA scale rule, and an explicit HTTP rule keeps requests waking it. The namespace's SAS keys are accepted in Terraform state, because the provider always stores them and they don't work with SAS off. This supersedes ADR-0001's and ADR-0002's "no outbox" points. | §9.1, §9.4 |
| 2026-12-25 | PA-222: a preset needs at least one learning step, while relearning steps may be empty. Elapsed study days alone decide between the short-term and the normal FSRS formulas, so a learning prompt answered on a later study day uses the normal ones. Added rules for shortened steps and for day starts on clock-change days. `scheduledDays` is 0 outside Review. | §5.1, §5.2, §5.3 |
| 2026-12-25 | PA-538: the Static Web App's deployment token is accepted in Terraform state, because `azurerm_static_web_app` always exports it. The state is in platform's private storage account, and the token only allows deploying to this site. | §9.4 |
| 2026-12-25 | PA-220: difficulty mean reversion uses the unclamped `D0(4)`, as in the reference; the spec clamped it. The maximum interval is a strict limit, so Hard, Good and Easy can tie at it, although `ts-fsrs` goes 1–2 days over. | §5.4 |
| 2026-12-25 | PA-218: the API and Jobs connect with their managed identities. The migrate job runs every module's migrations, and CI rolls out the API only after it succeeds. Learning's first migration grants the API identity `db_datareader` and `db_datawriter`. Platform grants the Jobs identity `db_owner`. Migrations stay backward compatible with the running API. | §9.3, §9.4 |
| 2026-12-24 | ADR-0005 (accepted): FSRS-6 and Anki's step, fuzz and load-balancer rules are written in C#. Conformance vectors come from `ts-fsrs` 5.4.2, and S and D match to 4 decimal places or 1e-6 relative, whichever is looser, because rounding alone breaks a strict 4 decimals at high stability. Corrected the post-lapse stability cap from `S` to `S / e^(w17·w18)`, as in the reference. | §5.4 |
| 2026-11-30 | PromptCards has no `infra/bootstrap`. Its resource group, state container and OIDC identity come from platform's bootstrap (platform ADR-0007, PA-262), and this repo keeps only `infra/main`. CI identifiers are GitHub Actions secrets, not variables, so they're masked in public logs. | §9.4 |
| 2026-11-29 | ADR-0002 (accepted): the backend is split into modules (Learning, Stats, Media, Identity) instead of one layered set. Stats reads Learning synchronously through `Learning.Contracts`. | §9.1 |
| 2026-11-29 | ADR-0001 (accepted): the database is a free-tier database on the shared platform SQL server, replacing the open question on the free offer. Jobs also run EF Core migrations as a manual Container Apps Job. Application Insights uses the shared platform Log Analytics workspace. | §9.1, §9.4, Sources |
| 2026-11-28 | Accepted: Card → Prompt naming, server-side Markdown rendering, an OAuth façade for MCP, living in `platform` and shared with TaskHive. Licence MIT. Reset prompts go to the front of the new queue. MCP has no preset access. No `.apkg` import and no push reminders. Repo is public. No accessibility requirements. iOS gets swipe gestures for answering (left = Again, right = Good). | §2, §3, §4.4, §6.3, §7.1, §7.3, §9.4, §10, §11 |
| 2026-11-28 | Spec re-based from the Anki reverse-engineering into the PromptCards spec. Anki is inspiration only. .NET backend on the shared Container Apps environment, Swift iOS and React web clients. MCP for adding, modifying and deleting cards and reading progress. Content edits restart learning, with old history kept but marked. Centralised core: clients review offline from precomputed study packs and upload answer events. Fixed card types (Basic, Reverse, Cloze) with Markdown. Scheduling kept as in Anki: FSRS-6, steps, fuzz, load balancer. Spec lives as Markdown in this repo. | All |

---

## Sources

- Anki behaviour and constants: [`reference/anki-reverse-engineered.md`](reference/anki-reverse-engineered.md) and its sources ([Anki Manual](https://docs.ankiweb.net/), [ankitects/anki](https://github.com/ankitects/anki))
- FSRS-6 formulas and defaults: [FSRS — The Algorithm](https://github.com/open-spaced-repetition/awesome-fsrs/wiki/The-Algorithm)
- FSRS implementations (no official .NET library; `ts-fsrs` 6.x defaults to FSRS-7): [awesome-fsrs](https://github.com/open-spaced-repetition/awesome-fsrs), [ts-fsrs](https://open-spaced-repetition.github.io/ts-fsrs/)
- Portfolio conventions: `../platform` (CLAUDE.md, ADR-0002, ADR-0004, ADR-0005), `../taskhive/docs/design-spec.md`
