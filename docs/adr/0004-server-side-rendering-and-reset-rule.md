# ADR-0004: Server-side Markdown rendering and the content-hash reset rule

**Date**: 2026-12-27
**Status**: accepted
**Deciders**: Łukasz Kot (with Claude Code)
**Jira**: PA-212

## Context

Card fields hold Markdown with math, code and images (spec §4.2). Two clients show them: a React web app and an iOS app that uses a `WKWebView`. Most content arrives over MCP, written by an AI, so it counts as untrusted input.

Editing a card's content restarts learning, but only for the prompts the edit affects (spec §4.4). One field can feed several prompts: changing the text of one cloze also changes what the other cloze prompts show. The server therefore needs a reliable way to tell which prompts look different after an edit.

The spec left three problems open:

- **Upgrades.** A new version of the Markdown library can produce different HTML from the same card. Compared with a stored hash, that looks like an edit and would reset the prompt.
- **Whitespace.** The spec collapsed all whitespace before hashing. That hides a changed indentation in a code block, which can be the whole point of a Python card.
- **Raw HTML.** The spec stripped it. Text such as `List<int>` outside a code span parses as an HTML tag, so part of it would silently disappear.

We checked Markdig 1.8.0 and HtmlSanitizer 11.0.103 with sample cards:

| Input | Markdig with `DisableHtml` | After HtmlSanitizer |
| --- | --- | --- |
| `List<int>`, `<script>…</script>` | Escaped, shown as text | Unchanged |
| `[x](javascript:alert(1))` | **Link kept** | Link target removed |
| `$x^2$` | `<span class="math">\(x^2\)</span>` | Kept only if `class` is allowed |
| Code fence with a language | `<code class="language-…">`, whitespace intact | Kept only if `class` is allowed |
| `![cat](media:<id>)` | `<img src="media:<id>">` | Kept only if the `media` scheme is allowed |

## Decision

### Rendering

**The server renders every prompt** into question and answer HTML, in two steps:

1. **Markdig** turns Markdown into HTML, with GFM tables, task lists, strikethrough and math. Raw HTML is never interpreted. It's shown as the text the author typed.
2. **HtmlSanitizer** filters the result with an allowlist of only the tags, attributes, classes and URL schemes that our rendering produces. This step is required, because Markdig doesn't sanitise its output.

Images load only from `media:<id>`. Other image URLs are removed, because they wouldn't work offline and would tell a third party when a card is studied.

The HTML is stored on the prompt, and study packs serve it from there. It keeps the `media:<id>` URLs. Signed URLs expire, so they're supplied separately (spec §6.1).

### Cloze deletions *(Amended by PA-229.)*

**Clozes are replaced in the Markdown before Markdig runs.** They have to work inside math and code, which a Markdig extension never sees, because those parsers take their content as it is.

- **Markers.** The hidden `[...]` and the revealed text are put between two marker sequences. After sanitising, each pair becomes `<span class="cloze">`. A pair is dropped where a span would break the content: inside math or code, or when its ends are in different elements.
- **Marker characters.** Each marker is a private-use character between two rare punctuation characters. Markdown treats its edges as punctuation, like the braces the author typed, so emphasis next to a cloze still works and `{{c1::a}}(b)` doesn't become a link.
- **Hints.** An empty marker pair follows the opening bracket, so a hint such as `x` can't become a checkbox or a link. It leaves nothing in the HTML.
- **Several lines.** Revealed text that spans lines gets no markers, because one in front of a code fence would stop it from being a code block.
- **Divider.** The `<hr class="answer">` between question and answer is added after sanitising, so a `---` typed by the author can't be mistaken for it.
- **Control characters** that HTML doesn't allow are removed before rendering.

### One shared bundle *(Amendment proposed by PA-235.)*

Both clients show the HTML with the same versioned bundle: the card CSS, KaTeX and a highlight.js theme (PA-235). KaTeX and highlight.js run in the client. The server's HTML contains the TeX and code source, so changing the bundle never changes the hash.

- **One source, two builds.** The source is `web/src/card-renderer`. The web app imports it. iOS gets a standalone folder with an HTML page, one script and the fonts, because a `WKWebView` can't load module scripts from `file://`. The folder's version is a hash of its contents.
- **Math** is drawn as KaTeX HTML, with MathML for screen readers. Browsers draw MathML on its own differently. Only elements with the class `math` are rendered, so other text that looks like TeX stays as typed. KaTeX's `trust` stays off, because card content is untrusted.
- **Code** is highlighted only when its fence names a language in highlight.js's common set. The language is never guessed.
- **Images:** the client passes a URL for each media id: a signed URL, or a local file when offline. An image without one shows its alt text. The HTML is parsed without being shown first, so a `media:` URL is never requested.
- **Light and dark** use the CSS `light-dark()` function, which follows the page's `color-scheme`, so a theme change needs no new render. It needs Safari or iOS 17.5, Chrome 123 or Firefox 120.

### Content hash

Each prompt has a content hash:

```
SHA-256(normalised question HTML + "\u001F" + normalised answer HTML)
```

Normalisation collapses each run of whitespace into one space, **except inside code blocks** (`<pre>`), where whitespace is kept as it is.

### Reset rule

When a card is saved, the server renders both the **old** and the **new** content with the current renderer, and compares the hashes of prompts with the same ordinal. The hashes are not stored.

If a prompt's hashes differ, whatever the size of the change:

- its content version increases by 1;
- its state becomes New, and it moves to the front of the new queue;
- a `reset` review event is written, with reason `content-edit`;
- its earlier review events are kept, marked with the old content version. They no longer count towards the prompt's state, but they still count in collection statistics.

A prompt whose hashes match keeps its schedule. Its stored HTML is still replaced with the new render. `POST /api/cards/preview` makes the same comparison without saving, so the user sees which prompts would restart.

Spec §4.4 has the full rule, including prompts that appear or disappear.

## Alternatives Considered

### Alternative 1: Rendering in each client
- **Pros**: No HTML to store or send. Editor previews wouldn't need the server.
- **Cons**: Two Markdown renderers, one in JavaScript and one in Swift, that would have to agree on every edge case. Each would need its own sanitising and cloze handling.
- **Why not**: The server has to know what a prompt shows to apply the reset rule. It would need a third renderer, or would have to trust a client's answer.

### Alternative 2: Comparing fields instead of rendered prompts
- **Pros**: No rendering needed to detect a change, and renderer upgrades don't matter.
- **Cons**: It needs separate rules for which prompts each field, cloze number and card type affects, and those rules must stay in step with rendering. It also resets on edits nobody can see, such as `*word*` changed to `_word_`.
- **Why not**: What matters is whether the user sees something different, and the rendered HTML answers that directly.

### Alternative 3: Comparing with a stored hash
- **Pros**: One render per save instead of two.
- **Cons**: Every upgrade that changes the HTML must ship with a job that re-renders all prompts and updates their hashes. If one is missed, saving a card can reset prompts that weren't edited.
- **Why not**: A second render is cheap, and a wrongly lost schedule can't be recovered easily.

## Consequences

### Positive
- A card looks the same on web and iOS, online and offline.
- One rule covers every card type and every way of editing.
- Renderer, sanitiser and bundle upgrades can't reset a prompt.
- Text that looks like HTML is never lost.

### Negative
- Fixing a typo restarts learning for every prompt that shows it. This is intended, and the user is warned before saving (spec §4.4).
- Each content save renders the card twice.
- A live preview in the editor needs a call to the server.
- The backend gains two dependencies, Markdig (BSD-2-Clause) and HtmlSanitizer (MIT, which brings in AngleSharp).

### Risks
- **Stored HTML goes stale.** After an upgrade, a prompt keeps its old HTML until its card is saved. If a sanitiser fix matters for security, all prompts need re-rendering. That is safe at any time, because re-rendering alone never resets a prompt.
- **An allowlist that is too narrow** silently removes valid content, such as math classes. PA-229's golden-file tests must cover every supported Markdown feature.
- **A renderer upgrade can hide or reveal a difference** between the old and new content. This affects only cards being edited at the time, and the comparison then matches what the user sees now.
