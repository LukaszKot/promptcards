# Anki — Design Specification (reverse-engineered)

> **Status:** Background research only (not requirements). The PromptCards spec is [`../design-spec.md`](../design-spec.md).
> **Scope:** A full functional and technical description of Anki (desktop 25.x/26.x, scheduler v3, schema 18, FSRS-6). It is written so it can serve as the reference blueprint for an Anki-compatible or Anki-inspired app (`promptcards`).
> **Confidence markers:** **[src]** = verified against Anki source code or official docs during research. **[k]** = from background knowledge, not re-verified, so check it before relying on it for compatibility.

---

## 1. Product overview

Anki is an offline-first spaced-repetition system (SRS). Users write **notes**. Notes are rendered through **templates** into **cards**. A **scheduler** decides when each card comes back, aiming to show it just before it would be forgotten.

**Design principles visible in the product**

1. **Local-first.** The collection is one SQLite file on the device. Sync is an add-on capability, not a requirement.
2. **Separate content from presentation.** Notes hold data (fields). Note types hold templates and CSS. One note can produce N cards.
3. **The scheduler is user-tunable but has sane defaults.** Options are grouped into shared *presets*.
4. **One core, many shells.** All business logic lives in a Rust core (`rslib`). Desktop (Python/Qt), AnkiDroid (Kotlin over JNI) and AnkiMobile reuse it. Web UI pieces (TypeScript/Svelte) are shared across clients.
5. **Extensibility.** Desktop has Python add-ons. Templates allow arbitrary HTML, CSS and JS. Scheduling can be tweaked with a JS hook.

**Primary user flows:** Add notes → Study (Deck list → Overview → Review loop) → Browse/Search/Edit → Stats → Sync → Import/Export shared decks.

---

## 2. Domain model

```
Collection 1─* NoteType 1─* Field
                        1─* Template (CardType)
Collection 1─* Note  *─1 NoteType
Note       1─* Card  (one per template ord, or one per cloze number)
Card       *─1 Deck  (home deck; plus optional original deck when in a filtered deck)
Deck       *─1 DeckConfig (preset)      [normal decks only]
Card       1─* RevlogEntry
Note       *─* Tag  (space-separated on note; tag registry table)
Collection 1─* Media file (flat folder, referenced by filename from field HTML)
```

| Entity | Meaning | Key rules |
|---|---|---|
| **Collection** | Everything a user has: one SQLite DB plus a media folder. | One per profile. Has a creation time `crt` that defines "day 0" for review due dates. **[src]** |
| **Note type** (model) | Field list + card templates + CSS. Kind is *standard* (0) or *cloze* (1). | Cloze types have exactly one template. Templates can't be added to them. **[src]** |
| **Field** | Named slot in a note type, ordered by `ord`. | Options: sticky, RTL, font, size, "collapse by default", "exclude from unqualified search", "use HTML editor by default". Avoid the reserved names `Tags`, `Type`, `Deck`, `Card`, `FrontSide`. **[src]** |
| **Template** (card type) | `qfmt` (front) and `afmt` (back) Mustache-like templates. Optional browser formats and a deck override. | A card exists for template *i* only if the front renders non-empty (§4.3). **[src]** |
| **Note** | Field values + tags + `guid`. | First field is used for duplicate detection within the same note type (`csum`). **[src]** |
| **Card** | A schedulable unit: (note, template ord). | Holds all scheduling state. Siblings = cards sharing a note. **[src]** |
| **Deck** | Hierarchical container. Name segments are separated by `::`. | Studying a parent includes its subdecks. Normal decks reference a preset. *Filtered* decks hold a search instead. **[src]** |
| **Deck config / preset** | Scheduling options shared by many decks. | Changes are not retroactive to already-scheduled due dates (except FSRS "reschedule on change"). **[src]** |
| **Tag** | Hierarchical via `::`. Note-level. | `tag:x` matches subtags. Special tags: `marked`, `leech`. **[src]** |
| **Flag** | Card-level colour, 0–7 (none, red, orange, green, blue, pink, turquoise, purple). | Stored in `cards.flags % 8`. **[src]** |
| **Revlog entry** | Immutable record of one answer or manual reschedule. | It is the training data for FSRS optimisation and the source for all stats. |

**Card states (user-facing):** New → Learning → Review (Young if interval < 21 days, Mature if ≥ 21) ↔ Relearning. Suspended and Buried are orthogonal "queue" overrides. **[src]**

---

## 3. Storage (SQLite, schema 18)

### 3.1 Tables

The `cards`, `notes`, `revlog` and `col` columns are unchanged since schema 11. Schema 15+ moved the JSON blobs out of `col` into normalised tables whose `config`/`common`/`kind` columns are **protobuf-encoded blobs**. **[src]**

**`cards`** **[src]**

| col | type | meaning |
|---|---|---|
| id | int PK | creation epoch **ms** |
| nid | int | note id |
| did | int | current deck |
| ord | int | template index, or cloze number − 1 |
| mod | int | modified, epoch s |
| usn | int | update sequence number (−1 = needs push) |
| type | int | 0 new, 1 learning, 2 review, 3 relearning |
| queue | int | −3 user-buried, −2 sched-buried, −1 suspended, 0 new, 1 intraday learn, 2 review, 3 interday learn, 4 preview |
| due | int | new: position; (re)learning intraday: epoch s; review / interday learn: day number relative to `col.crt`; filtered: position in filtered deck |
| ivl | int | days (0 for learning) |
| factor | int | ease ‰ (2500 = 2.5×) |
| reps, lapses | int | counters |
| left | int | remaining learning steps (v3: steps remaining) |
| odue, odid | int | original due and deck while in a filtered deck |
| flags | int | `flags % 8` = flag colour |
| data | text | JSON `CardData` (below) |

**`cards.data` JSON (`CardData`)** **[src]**: `pos` original new position, `s` FSRS stability (4 dp), `d` FSRS difficulty (3 dp), `dr` desired retention (2 dp), `decay` FSRS-6 decay (3 dp), `lrt` last review time (s), `cd` custom-data JSON (object, keys ≤ 8 bytes, total ≤ 100 bytes, for custom scheduling).

**`notes`** **[src]**: `id` (ms), `guid` (global id for sync/import merge), `mid` (note type id), `mod`, `usn`, `tags` (space-separated, padded with leading and trailing spaces), `flds` (field values joined by `0x1F`), `sfld` (sort field, declared integer so numeric values sort numerically), `csum` (first 8 hex digits of the SHA-1 of the stripped first field, as an int), `flags`, `data`.

**`revlog`** **[src]**: `id` (review time ms), `cid`, `usn`, `ease` (1–4 rating; 0 for manual), `ivl` (positive = days, negative = seconds), `lastIvl`, `factor` (ease ‰; with FSRS, difficulty mapped to 100–1100), `time` (ms, capped by "max answer seconds"), `type` (0 learn, 1 review, 2 relearn, 3 filtered, 4 manual, 5 rescheduled).

**`notetypes`**(id, name unicase UNIQUE, mtime_secs, usn, config blob) · **`fields`**(ntid, ord, name, config) PK(ntid, ord) · **`templates`**(ntid, ord, name, mtime_secs, usn, config) PK(ntid, ord) · **`decks`**(id, name UNIQUE, mtime_secs, usn, common blob, kind blob) · **`deck_config`**(id, name, mtime_secs, usn, config blob) **[k]** · **`config`**(KEY, usn, mtime_secs, val) **[k]** · **`tags`**(tag PK unicase, usn, collapsed, config) **[src]** · **`graves`**(oid, type 0 card / 1 note / 2 deck, usn) PK(oid, type) **[src]** · **`col`** (single row: crt, mod, scm schema-mod time, ver, usn, ls last sync; the legacy JSON columns are left empty) **[src]**

**Indexes** **[src]**: `cards(nid)`, `cards(did, queue, due)`, `cards(usn)`, partial `cards(odid) WHERE odid != 0`, `notes(csum)`, `notes(usn)`, `notes(mid)`, `revlog(cid)`, `revlog(usn)`, `graves(usn)`, plus unique name indexes on notetypes, decks, fields and templates.

### 3.2 Conventions

- **IDs are millisecond timestamps.** On collision, bump by 1.
- **`usn`** drives incremental sync. Local edits set `usn = -1`. After a sync, the server's USN is stamped on them.
- **`col.scm`** changes on any *schema-level* edit, such as adding or removing fields or templates or changing the note type of notes. A mismatch with the server forces a full (one-way) sync.
- **Unicase collation** is used for names. Text is NFC-normalised by default.

### 3.3 Media

- A flat folder `collection.media/` next to the DB. Fields reference files by bare filename (`<img src="x.jpg">`, `[sound:x.mp3]`).
- Files prefixed with `_` are treated as template/static assets and are never reported as unused.
- A separate media DB tracks `fname`, `csum` (SHA-1), `mtime` and `dirty`, plus `lastUsn` for media sync. **[k]**
- "Check Media" finds missing or unused files. Edits to an existing file are not detected; only add, remove and replace are. **[src]**

---

## 4. Templates and card generation

### 4.1 Template language **[src]**

| Syntax | Behaviour |
|---|---|
| `{{Field}}` | Field HTML, inserted unescaped |
| `{{FrontSide}}` | Back template only: the rendered front (front audio is not replayed) |
| `{{#F}}…{{/F}}` / `{{^F}}…{{/F}}` | Section shown if F is non-empty / empty |
| `{{text:F}}` | HTML stripped |
| `{{hint:F}}` | Click-to-reveal link |
| `{{type:F}}`, `{{type:nc:ci:F}}`, `{{type:cloze:Text}}` | Type-in answer, diffed on the back. One per card, single line. |
| `{{cloze:Text}}` | Cloze rendering for the current card's number |
| `{{furigana:F}}`, `{{kana:F}}`, `{{kanji:F}}` | Ruby text, written as `漢字[かんじ]` |
| `{{tts en_US speed=1.2 voices=…:F}}`, `[anki:tts lang=…]…[/anki:tts]` | Text to speech |
| Special fields | `{{Tags}}`, `{{Type}}`, `{{Deck}}`, `{{Subdeck}}`, `{{Card}}`, `{{CardFlag}}` |

Filters chain right to left (`{{text:hint:F}}`). **[k]** Templates share one CSS stylesheet per note type. The card is rendered in a webview with the classes `.card`, `.nightMode` and platform classes applied. **[k]**

### 4.2 Cloze **[src]**

- `{{c1::answer::hint}}`. Each distinct `cN` across cloze-referenced fields becomes one card (`ord = N − 1`).
- Several deletions can share a number. `{{c1,2::x}}` (2.1.56+) belongs to several cards.
- Nesting is allowed if strictly contained.
- `{{#c1}}` conditionals are available.

### 4.3 Generation rules **[src]**

1. For a standard note type, a card for template *i* exists iff `render(qfmt_i, note)` is non-empty after removing whitespace and empty conditionals.
2. If no template qualifies, one card from template 0 is still created, so the note can be saved.
3. Editing a note **adds** newly qualifying cards but **never deletes** cards that became empty. The "Empty Cards" tool deletes those explicitly.
4. A per-template deck override decides the target deck. Otherwise the deck chosen in the Add dialog is used.

### 4.4 Image Occlusion (23.10+) **[src]**

A built-in note type whose fields hold an image plus mask shapes (rectangle, ellipse, polygon, text; groupable). Each shape or group yields one card. It has two modes: *Hide All, Guess One* and *Hide One, Guess One*.

### 4.5 Stock note types

Basic · Basic (and reversed card) · Basic (optional reversed card), which adds the reverse when an "Add Reverse" field is filled · Basic (type in the answer) · Cloze · Image Occlusion.

---

## 5. Scheduling

### 5.1 Time model

- **Day rollover:** "Next day starts at" defaults to **4 AM** local time. **[src]** `today = days_elapsed(col.crt → now − rollover)`.
- **Review `due`** is an integer day number. Intraday learning `due` is epoch seconds.
- **Learn-ahead limit:** default **20 min**. Intraday learning cards due within this window can be shown early when nothing else is left, and they count in the learn count. **[src]**
- Buried cards are unburied at the rollover.

### 5.2 Preset options and defaults

| Group | Option | Default |
|---|---|---|
| Daily limits | New cards/day; Maximum reviews/day; per-deck override (preset / this deck / today only); *New cards ignore review limit*; *Limits start from top* | 20 / 200 **[k]**; both toggles off **[src]** |
| New cards | Learning steps; Graduating interval; Easy interval; Insertion order (sequential / random) | `1m 10m`; 1 d; 4 d; sequential **[k]** |
| Lapses | Relearning steps; Minimum interval; Leech threshold; Leech action | `10m` **[k]**; 1 d; 8; tag + suspend **[src]** |
| Display order | New gather order (deck, deck→random notes, ascending/descending position, random notes, random cards); New sort order; New/review mix; Interday-learning/review mix; Review sort order (due→random by default, …, relative overdueness or ascending retrievability with FSRS) | **[src]** |
| Burying | Bury new / review / interday-learning siblings | **[src]** |
| Audio | Don't autoplay; skip question audio on answer replay | autoplay on **[src]** |
| Timers | Max answer seconds; on-screen timer; stop timer on answer | 60 s **[src]** |
| Auto advance | Seconds to show question / answer; action | off **[src]** |
| Easy days | Per weekday: Normal / Reduced / Minimum | all Normal **[src]** |
| FSRS | Global on/off; per preset: desired retention, parameters (`w`), optimize, simulator, historical retention, ignore reviews before, reschedule on change | DR 0.90; historical 0.90; reschedule off **[src]** |
| Advanced (SM-2) | Max interval; starting ease; easy bonus; interval modifier; hard interval; new interval (lapse multiplier) | 36500 d; 2.50; 1.30; 1.00; 1.20; 0.00 **[src]** |
| Global | Custom scheduling JS | empty **[src]** |

### 5.3 Learning and relearning step machine **[src]**

State: `remaining_steps`, `scheduled_secs`, `elapsed_secs`, optional `memory_state`.

| Button | With a step available | Past the last step |
|---|---|---|
| Again | Back to step 1, delay = step[0] | — |
| Hard | Same step. Delay = avg(step[i], step[i+1]) on the first step; current step on the last step. With a single step: 1.5× step, capped at step + 1 day. | — |
| Good | Advance one step | **Graduate** at the graduating interval (FSRS: its Good interval) |
| Easy | **Graduate** immediately at the easy interval. Always later than Good: min = fuzzed Good + 1. | same |

- Intraday steps keep `queue = 1` with `due` in epoch seconds. A step crossing the rollover becomes `queue = 3` with `due` as a day number (*interday learning*).
- Learning cards get up to **5 min** of extra random delay. This is not shown on the buttons. **[src]**
- **FSRS short-term:** if allowed and the FSRS interval is < 0.5 day, the card stays in learning with `scheduled_secs = interval × 86400` (empty learning steps let FSRS drive this). **[src]**
- Relearning works the same way, using the relearning steps. If there are none, the card goes straight back to review with the lapse interval.

### 5.4 SM-2 review scheduling (Anki variant) **[src]**

Constants: initial ease 2.5, min ease 1.3. Ease changes: Again −0.20, Hard −0.15, Good 0, Easy +0.15.
Let `cur = max(scheduled_days, 1)`, `late = max(elapsed − scheduled, 0)`, `ease = factor/1000`.

```
hard = cur × hard_mult                         min: (hard_mult ≤ 1 ? 0 : scheduled+1)
good = (cur + late/2) × ease                   min: (hard_mult ≤ 1 ? scheduled+1 : hard+1)
easy = (cur + late) × ease × easy_bonus        min: good + 1
each → × interval_modifier → fuzz (§5.6) → clamp [max(min,1), max_ivl]
again (lapse): lapses += 1; ivl = max(cur × new_interval_mult, min_interval) (fuzzed), enter relearning
```

**Early reviews** (from filtered decks, `elapsed < scheduled`), unfuzzed:
- `hard = max(elapsed × hard_mult, scheduled × hard_mult / 2)`
- `good = max(elapsed × ease, scheduled)`
- `easy = good × (easy_bonus − (easy_bonus − 1)/2)`

**Leech:** triggers when `lapses ≥ threshold && (lapses − threshold) % ceil(threshold/2) == 0`. The action is tag `leech`, plus optionally suspend. A threshold of 0 disables it.

### 5.5 FSRS-6 (default modern scheduler) **[src]**

Memory state per card: **S** (stability, in days, until R = 90%), **D** (difficulty 1–10), and the review time. Ratings G ∈ {1 Again, 2 Hard, 3 Good, 4 Easy}. Indices are zero-based. There are 21 parameters `w0…w20`.

```
factor  = 0.9^(−1/w20) − 1
R(t,S)  = (1 + factor · t/S)^(−w20)                      # forgetting curve; R(S,S)=0.9
I(r,S)  = S/factor · (r^(−1/w20) − 1)                    # interval for desired retention r
S0(G)   = w[G−1]
D0(G)   = w4 − e^(w5·(G−1)) + 1                           (clamp 1..10)
ΔD      = −w6·(G−3);  D' = D + ΔD·(10−D)/9                # linear damping
D''     = w7·D0(4) + (1−w7)·D'                             # mean reversion (clamp 1..10)
S'_recall = S·(1 + e^w8·(11−D)·S^(−w9)·(e^(w10·(1−R)) − 1)·m(G)),  m: Hard=w15, Good=1, Easy=w16
S'_lapse  = min(S, w11·D^(−w12)·((S+1)^w13 − 1)·e^(w14·(1−R)))
S'_sameday= S·e^(w17·(G−3+w18))·S^(−w19)                  # reviews within the same day
default w = [0.212, 1.2931, 2.3065, 8.2956, 6.4133, 0.8334, 3.0194, 0.001, 1.8722, 0.1666,
             0.796, 1.4835, 0.0614, 0.2629, 1.6483, 0.6014, 1.8729, 0.5425, 0.0912, 0.0658, 0.1542]
```

- **Optimiser:** fits `w` per preset from the revlog by gradient descent (`fsrs-rs`, Burn) on log-loss. A monthly re-run is recommended. Optional "health check". **[src]**
- **Simulator / "Help me decide":** Monte-Carlo workload against desired retention. **[src]**
- **Missing history:** "historical retention" seeds the memory state for cards whose old revlog is missing. **[src]**
- With FSRS on, the ease deltas are still written, the interval modifier is ignored, and the review sort can use *ascending retrievability*. **[src]**
- **FSRS-7** is described upstream: 34 params, dual short/long stability, fractional intervals. It is *not* confirmed as shipping in Anki. **[src]**

### 5.6 Fuzz **[src]**

Intervals < 2.5 d are not fuzzed. Otherwise `delta = 1 + Σ factor·max(0, min(ivl,end) − start)` over these bands:

| band | factor |
|---|---|
| [2.5, 7) | 0.15 |
| [7, 20) | 0.10 |
| [20, ∞) | 0.05 |

`bounds = round(ivl ± delta)`, clamped to [min, max]. If lower == upper and 2 < upper < max, then upper += 1.
`fuzzed = floor(lower + f·(1 + upper − lower))` with `f ∈ [0,1)`. The seed is deterministic per card and review count, so the preview shown on the buttons equals the outcome.

### 5.7 Load balancer and Easy Days **[src]**

When enabled and the interval is ≤ 90 d, pick a day in the fuzz range by seeded weighted sampling:

```
weight(day) = 1                                   if no reviews due that day
            = (1/count)^2.15 · (1/target_ivl)^3 · sibling_mod · easy_day_mod
```

- **sibling_mod:** 1e-6 on a day where a sibling is due, then 0.2, 0.4, … up to 1.0 at ±5 days.
- **Easy-day modifiers:** Normal 1.0, Minimum 0.0001, Reduced 0.5. A Reduced day is treated as Minimum when its load exceeds the average of the other days.
- The cache spans 99 days.

### 5.8 Queue building (v3) **[src]**

1. Scope = the selected deck + descendants. With *limits start from top*, ancestors' limits apply too.
2. **Limit tree:** every deck's remaining new and review counts (`limit − done today`) are capped by its ancestors within scope. Interday learning counts against the review limit. New cards also respect the review limit unless *new ignore review limit* is set.
3. **Gather** intraday learning first, then interday learning, then reviews (both sorted per *review sort order*), then new (per *gather order*). Siblings are buried as configured, tracked via `seen_note_ids`. A card type gathered earlier wins.
4. **Merge:** interday learning is merged with reviews (before / after / mix), then new is merged with that (before / after / mix). "Mix" uses an even interleaver (`Intersperser`).
5. **Intraday learning** is a separate deque sorted by due time. It is shown whenever an entry is due (≤ now, or ≤ now + learn-ahead when the main queue is empty), taking priority over the main queue.
6. **Counts shown:** New · Learn (intraday due ≤ cutoff + all interday) · Review.
7. After each answer the queue is updated incrementally (pop + requeue the learning card). Undo restores the previous queue state.

### 5.9 Filtered decks and Custom Study **[src]**

- A filtered deck = up to 2 × (search, limit, order). Cards are *moved* in: `odid`/`odue` are saved, and `did` is set to the filtered deck.
- Suspended and buried cards are excluded. A card can be in at most one filtered deck.
- **Reschedule on:** answers count normally, using the home preset. Early reviews use the early-review formula.
- **Reschedule off:** preview mode with configurable Again/Hard/Good delays. Easy returns the card home unchanged.
- Empty / Rebuild / Delete return cards home.
- **Custom Study presets:** increase today's new or review limit (no filtered deck); review forgotten cards (n days); review ahead; preview new; cram by state and tags. They create or replace "Custom Study Session".

### 5.10 Manual scheduling actions

Bury card/note · Suspend · Forget/Reset (to new; optionally restore original position and reset counts) · Set Due Date (`0`, `1-7`, `3!` to also set the interval) · Reposition new cards · Change deck · Change note type (schema change). Each of these writes a revlog row of type *manual* or *rescheduled*. **[src]/[k]**

### 5.11 Custom scheduling hook **[src]**

A global JS snippet runs in the reviewer with `states.{current,again,hard,good,easy}` and `customData` (persisted in `cards.data.cd`). It may mutate the next states before the answer.

---

## 6. Review UX

**Screens:** Deck list (tree with New/Learn/Due counts, gear menu per deck) → Overview (counts, description, Study Now, Custom Study, unbury) → Reviewer (webview card + bottom bar).

**Reviewer loop** **[src]**

1. Render the question. Autoplay its audio.
2. Space / Enter shows the answer, rendered from `afmt` (usually containing `{{FrontSide}}<hr id=answer>…`).
3. Show the buttons Again · Hard · Good · Easy, each labelled with its next interval.
4. Answer with 1–4, or Space for Good.
5. Write the revlog entry and update the card in one transaction. Undo is available.

**Shortcuts:** `1-4` answer · `Space/Enter` show/Good · `E` edit · `R`/`F5` replay audio · `-` bury · `@` suspend · `*` mark · `Ctrl+1..7` flag · `Ctrl+Z` undo · `I` card info · `S` overview · `/` study deck picker. (Letters other than 1–4, Space, S and / are **[k]**.)

**Other:** a timebox notification every N minutes; an on-screen timer; auto-advance; a type-answer diff (green, red and missing characters); night mode; "Previous card info". Answer time is capped by "max answer seconds".

---

## 7. Browser and search

**Browser:** a two-mode table (cards / notes). It has a sidebar (saved searches, decks, note types, card types, flags, card states, tags), configurable columns, sorting, and an inline editor with live preview. Bulk operations include change deck, change note type, tags, flags, reposition, set due date, forget, suspend, delete, find & replace (regex), find duplicates, and export selection. **[src]/[k]**

**Search language** **[src]**

| Kind | Syntax |
|---|---|
| Text | `dog` (substring, all fields) · `"a dog"` · `w:dog` · `d_g` `d*g` · `nc:uber` · `re:\d{3}` · `sc:` (ignore cloze markup, 25.07+) |
| Fields | `front:dog` (exact) · `front:*dog*` · `front:` (empty) · `front:_*` (non-empty) · `fr*:x` · `front:re:…` |
| Structure | `deck:a::b` (incl. children) · `deck:filtered` · `preset:"Default"` · `note:Basic` · `card:1` / `card:Forward` · `tag:a` (incl. subtags) · `tag:none` |
| State | `is:due/new/learn/review/suspended/buried/buried-sibling/buried-manually` · `flag:0-7` |
| Properties | `prop:ivl>=10` · `prop:due=-1` · `reps` · `lapses` · `ease` · `pos` · `prop:s/d/r` (FSRS) · `prop:rated=-7` · `prop:resched=0` · `prop:cdn:key>5` / `prop:cds:key=v` · `has-cd:key` |
| History | `rated:7:1` · `introduced:365` · `added:7` · `edited:n` |
| IDs | `nid:…` · `cid:a,b` |
| Logic | implicit AND · `or` · `-` NOT · `( … )` · escape with `\` |

**Implementation:** parse into an AST, then compile to SQL over `cards c JOIN notes n`. Field searches use a regex over `flds` split by `0x1F`.

---

## 8. Editor (Add / Edit)

- Note type and deck pickers. A rich-text editor per field (contenteditable). Each field can toggle to an HTML editor with CodeMirror. **[src]**
- Formatting (B/I/U, sub/super, colour, lists, align), clear formatting, cloze button (`Ctrl+Shift+C`; Alt reuses the current number), MathJax `\(..\)` `\[..\]`, LaTeX `[latex]…[/latex]`, attach / paste / record media, image occlusion editor, sticky fields (pin). **[src]**
- Live duplicate warning on the first field (same note type). Tag editor with autocomplete. `Ctrl+Enter` adds. A History button lists recent adds. **[src]**
- Paste keeps formatting; Shift+paste strips it (the default can be inverted). Text is NFC-normalised. **[src]**

---

## 9. Statistics

**Deck- or collection-scoped, with ranges of 1 month / 1 year / deck life** **[src]**

- Today summary
- Future Due forecast with daily load
- Calendar heatmap
- Reviews (count and time) split into learn / young / mature / relearn / filtered
- Card Counts pie
- Review Intervals
- Ease (SM-2), or Stability, Difficulty and Retrievability distributions (FSRS), with estimated total knowledge
- Hourly breakdown
- Answer buttons
- Added
- True Retention table (first review of the day; Again = fail)

**Card Info:** added date, first/latest review, interval, ease or D/S/R, reviews, lapses, average and total time, position, card/note type, deck, IDs, full revlog table.

---

## 10. Sync

### 10.1 Collection sync **[src]/[k]**

- **Transport:** HTTPS POST to `/sync/<method>`. Protocol versions 8–11 are served by rslib 26.09. v11 uses zstd bodies plus an `anki-sync` header, and its full downloads are schema 18. v8–10 use multipart + gzip and schema 11. Auth is `hostKey` from login, plus a per-session `skey`.
- **Incremental algorithm (USN-based):**
  1. `meta`: compare `scm` (schema), `mod`, `usn` and media USN. If `scm` differs → full sync is required.
  2. `start`: exchange graves (deletions).
  3. `applyChanges`: notetypes, decks, deck configs, tags, config. Last-modified wins.
  4. `chunk` / `applyChunk`: stream revlog, cards and notes with `usn = -1` or above the peer's last USN. Conflicts resolve by newer `mod`; revlog is a union.
  5. `sanityCheck2`: compare counts. A mismatch forces a full sync.
  6. `finish`: the server bumps the USN, and the client stamps its pending rows.
- **Full sync:** upload or download the whole DB. Triggered by the first sync, a schema change, a failed sanity check, or a user "force one-way". Merging is impossible across a schema change, so the user picks a side.
- **Revlog** is append-only. Reviewing the same card on two devices keeps both entries, and the card state comes from the latest answer.

### 10.2 Media sync **[src]/[k]**

A separate endpoint (`/msync/`) with its own USN. Changes are exchanged as file lists (name + SHA-1, or deletion) in batched zip uploads and downloads. Media always merges, even on a one-way collection sync. Deletions only propagate once media is fully in sync.

### 10.3 Server

AnkiWeb (hosted; 100 MB payload limit; deletion after 6 months inactive) or the bundled self-host server (`anki --syncserver`, `python -m anki.syncserver`, or `cargo install … anki-sync-server`). Self-host env vars: `SYNC_USER1=user:pass…`, `PASSWORDS_HASHED`, `SYNC_BASE`, `SYNC_HOST`, `SYNC_PORT`, `MAX_SYNC_PAYLOAD_MEGS`. It speaks plain HTTP, so put TLS in front. **[src]**

---

## 11. Import / export **[src]**

| Format | Contents | Notes |
|---|---|---|
| `.colpkg` | Whole collection + media | Importing **replaces** the collection |
| `.apkg` | Deck(s) + their notes, note types, optionally scheduling, presets and media | Merges by note `guid`; the newer `mod` wins; note types are matched by id + schema |
| Plain text / CSV | Notes, one per line | Header directives such as `#separator:tab`, `#html:true`, `#notetype column:1`, `#deck:…`, `#tags column:`, `#guid column:` **[k]**. Updates by first field or guid. |
| Cards in plain text | Rendered question and answer | Export only |

**Package layout (zip):** `meta` (protobuf `PackageMetadata`, version Legacy1/Legacy2/Latest), the collection file (`collection.anki2` / `collection.anki21` = schema 11; `collection.anki21b` = schema 18, zstd-compressed), a `media` map, and media files stored as `0`, `1`, `2`… Latest compresses media with zstd and stores the map as protobuf rather than JSON. **[src]/[k]**

**Backups:** periodic automatic `.colpkg` backups (default every 30 min while changing; keeps daily, weekly and monthly tiers). **[k]**

---

## 12. Architecture

```
┌────────────── Clients ───────────────┐
│ Desktop: Python (aqt, PyQt6)         │
│ AnkiDroid: Kotlin  ── JNI (rsdroid)  │
│ AnkiMobile (iOS)   ── rslib [k]      │
│ Shared web UI: TypeScript + Svelte   │  ← reviewer, editor, deck options, stats, IO editor
└───────────────┬──────────────────────┘
                │ protobuf-encoded RPC (proto/anki/*.proto: services + messages)
┌───────────────▼──────────────────────┐
│ rslib (Rust): collection, storage    │
│ (SQLite), scheduler v3 + FSRS        │
│ (fsrs-rs), search→SQL, templates,    │
│ import/export, sync client & server, │
│ undo, media, i18n (Fluent)           │
└──────────────────────────────────────┘
```

- **Backend boundary:** every operation is a protobuf service method (e.g. `SchedulerService.GetQueuedCards`, `AnswerCard`, `SearchService.SearchCards`). The Python `pylib` wraps it as the `anki` package. The Qt layer `aqt` adds windows and add-on hooks. **[src]**
- **Undo:** operations return `OpChanges`. The backend records per-op undoable changes, giving multi-step undo/redo with named actions. UI listeners refresh only the affected views. **[k]**
- **Webviews:** desktop uses Qt WebEngine, mobile uses system webviews. Pages talk back via a bridge (`pycmd` / `bridgeCommand`) and post protobuf to the backend through a local HTTP media server. **[k]**
- **i18n:** Fluent `.ftl` files are shared across all clients. **[k]**
- **Add-ons (desktop):** Python packages using `gui_hooks` and monkey-patching, distributed via AnkiWeb codes. AnkiConnect is the de-facto local REST API. **[k]**
- **License:** AGPL-3.0 (desktop, rslib); AnkiDroid is GPL-3.0; AnkiMobile is proprietary. **[k]**

---

## 13. Non-functional requirements (as Anki behaves)

| Area | Behaviour |
|---|---|
| Offline | 100% of features work offline except sync and shared-deck download |
| Integrity | "Check Database" repairs invalid due/ord values, missing note types, orphan cards and field-count mismatches, then forces a full sync if needed **[k]** |
| Atomicity | Each answer = one transaction (card update + revlog insert + undo entry) |
| Performance | Collections of 100k+ notes and millions of revlog rows. Queue building and search must stay at interactive latency, which is why the `(did, queue, due)` index exists |
| Determinism | Fuzz and load balancing are seeded per card, so the button preview equals the result and the outcome is reproducible across devices |
| Compatibility | Older clients can't read `.anki21b`. The "support older Anki versions" export emits schema 11 |
| Privacy | No account is required. AnkiWeb data is deleted after 6 months of inactivity |

---

## 14. Implications for `promptcards`

If building an Anki-like app, the suggested **MVP cut** is:

1. **Data model:** Collection / NoteType / Field / Template / Note / Card / Deck / Preset / Revlog, as in §2–3. Keep ms-timestamp ids, `guid`, `usn` and `mod` from day one, so sync and `.apkg` import are possible later.
2. **Templates:** `{{Field}}`, `{{FrontSide}}`, `#`/`^` sections, `cloze:`, `type:`. Generation rules as in §4.3.
3. **Scheduler:** learning steps (§5.3) + FSRS-6 (§5.5) with default `w` + fuzz (§5.6). Skip SM-2, the load balancer, easy days and filtered decks for v1.
4. **Queue:** daily limits, the intraday learning deque, and simple review → new ordering.
5. **Import:** `.apkg` (Latest + Legacy2) reader. This is the biggest adoption lever, because shared decks exist in this format.
6. **Later:** search DSL, stats, sync (own protocol, or Anki-compatible), image occlusion, optimiser.

Reusing `fsrs-rs` / `ts-fsrs` / `py-fsrs` (MIT/BSD) avoids re-implementing FSRS. Reusing `rslib` directly would make the app AGPL.

---

## 15. Open questions

1. **Goal:** is `promptcards` meant to be **Anki-compatible** (read and write `.apkg`, sync with AnkiWeb or a self-host server) or only **Anki-inspired**? This decides whether §3 must be matched byte-for-byte.
2. **Platform and stack:** web, mobile, desktop? This decides between `ts-fsrs`, `fsrs-rs` or `py-fsrs`, and the storage layer.
3. **"Prompt" in the name:** is there an LLM-generated-cards angle? If so, it needs its own spec section (generation pipeline, review of AI cards, provenance fields).
4. **Items marked [k]** should be verified against source before being implemented for compatibility. The main ones are the `deck_config`/`config` tables, the media DB schema, the sync method sequence, and backup defaults.

---

## Sources

- Anki Manual: [Getting started](https://docs.ankiweb.net/getting-started.html), [Studying](https://docs.ankiweb.net/studying.html), [Deck options](https://docs.ankiweb.net/deck-options.html), [Filtered decks](https://docs.ankiweb.net/filtered-decks.html), [Leeches](https://docs.ankiweb.net/leeches.html), [Editing](https://docs.ankiweb.net/editing.html), [Field templates](https://docs.ankiweb.net/templates/fields.html), [Card generation](https://docs.ankiweb.net/templates/generation.html), [Searching](https://docs.ankiweb.net/searching.html), [Stats](https://docs.ankiweb.net/stats.html), [Preferences](https://docs.ankiweb.net/preferences.html), [Syncing](https://docs.ankiweb.net/syncing.html), [Sync server](https://docs.ankiweb.net/sync-server.html), [Exporting](https://docs.ankiweb.net/exporting.html)
- Anki source ([ankitects/anki](https://github.com/ankitects/anki)): [architecture.md](https://github.com/ankitects/anki/blob/main/docs/architecture.md), `rslib/src/storage/schema11.sql`, `storage/upgrades/schema15/17/18_upgrade.sql`, `storage/card/data.rs`, `scheduler/states/{review,learning,fuzz,load_balancer}.rs`, `scheduler/queue/builder/mod.rs`, `import_export/package/meta.rs`, [PR #2647 media sync](https://github.com/ankitects/anki/pull/2647)
- [AnkiDroid wiki: Database Structure](https://github.com/ankidroid/Anki-Android/wiki/Database-Structure)
- [Anki-Android-Backend (JNI bridge)](https://github.com/david-allison/Anki-Android-Backend), [PR #765](https://github.com/ankidroid/Anki-Android-Backend/pull/765)
- [FSRS: The Algorithm (awesome-fsrs wiki)](https://github.com/open-spaced-repetition/awesome-fsrs/wiki/The-Algorithm)
- Sync protocol notes from third-party implementations: [anki-cloud ADR 0003](https://github.com/danielpmichalski/anki-cloud/blob/main/docs/decisions/0003-fork-rust-ankitects-sync-server.md), [Rubi_for_vita #220](https://github.com/bee-san/Rubi_for_vita/issues/220), [anki-api](https://github.com/lukastk/anki-api), [AnkiDroid PR #22544](https://github.com/ankidroid/Anki-Android/pull/22544)
