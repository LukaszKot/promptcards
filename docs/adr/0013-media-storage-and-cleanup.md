# ADR-0013: Media storage, SVG sanitising and cleanup

**Date**: 2027-01-01
**Status**: proposed
**Deciders**: Łukasz Kot (with Claude Code)
**Jira**: PA-231

## Context

Cards show images from `media:<id>` (ADR-0004). ADR-0001 keeps them in a private Blob Storage container and serves them through user-delegation SAS URLs, and ADR-0011 added the `media.Media` table. Still open:

- how an upload is checked, above all SVG, which can carry scripts and load other files;
- what happens when the database and Blob Storage disagree, because no transaction covers both;
- what "cleaned up after 30 days" counts from;
- how the nightly job finds every user's media, because ADR-0009 asks for a decision on anything that crosses users;
- how browsers read an image after a redirect to another site.

## Decision

### Uploads

- **The type comes from the bytes.** PNG, JPEG, GIF and WebP are recognised by their signature, and SVG by its root element. The file name and the type the client declares are ignored.
- **Raster images aren't decoded.** A damaged PNG is stored and shows as a broken image to its owner only.
- **The hash covers the stored bytes**, so for SVG it's taken after sanitising. Sanitising the same file always gives the same bytes.
- **A file the user already has** gives the existing id, even when the user is at the quota, because nothing is added.
- **The quota** is 1 GB (1,073,741,824 bytes) per user, summed from the table. Parallel uploads can go over it by a few files.

### SVG

SVG is parsed as XML and only what's on an allowlist is kept. It uses the .NET runtime alone, so it lives in the Domain project.

- **DTDs** are skipped and nothing external is loaded. A file that uses an entity from its DTD is refused.
- **Nesting** deeper than 256 levels is refused, and the file is rebuilt in one pass. Otherwise a small crafted file could keep the API busy for minutes.
- **Elements and attributes** outside the allowlist are removed. That covers scripts, `on…` handlers, `foreignObject` and SVG animation elements. CSS animations stay, because they can't run a script or load a file. Namespace declarations are replaced with the two SVG needs. Links lose their target but keep what's inside them.
- **References** may point only inside the file (`#id`) or, for `<image>`, to an embedded PNG, JPEG, GIF or WebP.
- **CSS** is removed when it contains `@import`, a backslash, or `image()`, `image-set()`, `src()` or a `url()` that isn't `url(#…)`. A backslash can spell `url` in a way that a text search misses.

Browsers already refuse to run scripts or load files for an SVG in an `<img>`. Sanitising covers the other case, when someone opens the signed URL itself.

### Blobs

- **The blob's name is the media id.** A signed URL then shows no user id, and a file uploaded again after its cleanup gets a new blob.
- **Upload writes the blob first, then the row.** Cleanup deletes the row first, then the blob. A failure in between can leave a blob that nothing points to, but never a row without its blob.

### Signed URLs

- `GET /api/media/{id}` redirects to a read-only URL that is valid for 15 minutes. Study packs will ask for 24 hours (PA-239).
- In Azure the API signs with a user delegation key. Tests use a connection string, because Azurite offers user delegation only over HTTPS with token sign-in, so that path is first exercised after a deploy.
- **CORS:** the storage account allows `GET` from any origin. After a redirect to another site, browsers send `Origin: null`, which no list of sites can match. The signature still decides who can read a blob.

### Cleanup

- `Media.UnreferencedSince` is when the file stopped being used. It's set on upload, cleared by the nightly job when a prompt shows the file, and set again when none does. Uploading the file again restarts it.
- **The clock is as fine as the nightly run.** A card that shows a file and drops it again between two runs isn't noticed, so the clock keeps its earlier start.
- The nightly job deletes files that have been unreferenced for 30 days. Blob soft delete keeps the bytes for another 7 days.
- **Cards in Trash count as references**, because they can be restored.
- **References are read from the prompts' HTML**, through `IReferencedMediaProvider` in `Learning.Contracts`. Everything a card shows is in the HTML of one of its prompts.
- **Across users:** one query, which lists the users who have media, ignores the `"User"` filter. The job then cleans up each user in their own scope, with the filter on.
- **Jobs uses Mediator too.** Its cleanup writes with `ExecuteUpdate` and `ExecuteDelete`, so it needs no unit of work.
- The Jobs identity gets Storage Blob Data Contributor on the `media` container only.

## Alternatives Considered

### Alternative 1: Refuse SVG
- **Pros**: No sanitiser to maintain.
- **Cons**: Diagrams are often SVG, and AI clients write it easily.
- **Why not**: PA-231 asks for it.

### Alternative 2: Sanitise SVG with HtmlSanitizer
- **Pros**: Already a dependency, and maintained by others.
- **Cons**: It parses HTML, not XML. An `<img>` needs well-formed XML with its namespaces, which HTML output doesn't guarantee.
- **Why not**: A small allowlist over `System.Xml` keeps the file valid.

### Alternative 3: Count the 30 days from the upload
- **Pros**: No new column.
- **Cons**: An old image that an edit drops would be deleted the next night. Uploading an old, unused image again could return an id that is about to be deleted.
- **Why not**: The owner chose the later clock.

### Alternative 4: Search the cards' fields for references
- **Pros**: Reads the text the user wrote.
- **Cons**: `JSON_VALUE` returns null for text over 4,000 characters, so an image in a long field would look unused.
- **Why not**: It could delete images that are in use.

### Alternative 5: Learning publishes an event whenever a card's images change
- **Pros**: The state is current at all times.
- **Cons**: Needs counting per card, and handling of Trash, purge and redelivery.
- **Why not**: Cleanup runs once a night, so a nightly scan is enough.

## Consequences

### Positive
- Images are served straight from Blob Storage, and no storage key exists.
- A user has 30 days to use an image again, counted by the nightly runs.

### Negative
- An SVG that relies on something removed, such as an external font, an SVG animation element or text drawn as HTML, looks different after upload.
- The nightly job reads the HTML of every prompt that has an image.

### Risks
- **Blobs without a row** use storage until someone deletes them by hand. They need a failure between two writes, or two identical uploads at once.
- **A card saved with an old image while the nightly job is deleting it** shows a broken image. The image must have been unreferenced in every nightly run for 30 days.
- **An old image used only between two nightly runs**, and already dropped by the second, can be deleted that night even though a card showed it hours before. The same can happen to an image used only while the nightly job was failing. Uploading it again gives it a new id.
- **Showing media outside a prompt's HTML** later, such as in a deck description, must extend `IReferencedMediaProvider`, or the cleanup deletes files in use.
- **Anyone with a signed URL** can read that one image until it expires.
