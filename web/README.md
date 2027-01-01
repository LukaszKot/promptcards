# PromptCards web

The React web client ([ADR-0012](../docs/adr/0012-web-app.md)). Node 24 or later.

```sh
npm ci
npm run dev          # http://localhost:5173
npm run lint
npm run format:check
npm test             # Vitest
npm run build
npm run e2e          # Playwright against dist/, with Entra and the API faked
npm run test:full-stack       # Playwright against the real API and database in Docker
npm run build:card-renderer   # the iOS card renderer, in dist-card-renderer/
```

Run `npx playwright install chromium` once to get the browser. `npm run e2e` needs a build with the settings from the "Build for the smoke test" step in `.github/workflows/web.yml`.

## E2E tests

`npm run test:full-stack` builds the API and Jobs images, starts them with SQL Server, the Service Bus emulator, Azurite and a mock token issuer, builds the web app and runs the tests in `full-stack/` ([ADR-0006](../docs/adr/0006-testing-strategy.md)). It needs Docker and the free ports 4174 and 5280. The API's log is in `test-results/api.log`.

The two images stay on the machine as `promptcards-e2e-api` and `promptcards-e2e-jobs`, so the next run builds faster.

Testcontainers for Node doesn't read Docker contexts. With Colima, set these first:

```sh
export DOCKER_HOST="unix://$HOME/.colima/default/docker.sock"
export TESTCONTAINERS_DOCKER_SOCKET_OVERRIDE=/var/run/docker.sock
```

If it reports a missing `docker-credential-…` program, also set `DOCKER_AUTH_CONFIG='{}'`. All the images are public.

Image URLs from the API have the host `azurite`, which the browser can't resolve. The first test that shows an image has to map it.

## Settings

The app reads its settings at build time and won't start without them. For local development, put them in `web/.env.local`, which isn't committed:

```sh
VITE_AUTH_CLIENT_ID=<web_client_id output>
VITE_AUTH_AUTHORITY=https://<tenant name>.ciamlogin.com/<tenant id>
VITE_API_SCOPE=<api_scope output>
VITE_API_BASE_URL=<API URL>
```

The outputs are described in [`infra/README.md`](../infra/README.md). Sign-in works from `http://localhost:5173/`, which is a registered redirect URI. The service worker runs only in the built app, not in `npm run dev`.

## Deployment

`.github/workflows/web.yml` deploys the app to Azure Static Web Apps: to production on merge to `main`, and to a preview for each PR. Previews show only the sign-in page. See [`infra/README.md`](../infra/README.md#static-web-app).

`public/staticwebapp.config.json` sends unknown paths to `index.html`. Files in `/assets/` have a content hash in their name and are cached for a year. Everything else, including the service worker, is checked with the server on each use.

## Card renderer

`src/card-renderer` turns the server's card HTML into what the user sees: styles, math, code highlighting and images ([ADR-0004](../docs/adr/0004-server-side-rendering-and-reset-rule.md)). The web app uses it through `src/components/CardHtml.tsx`. Load that component lazily, because KaTeX and highlight.js are large.

`npm run build:card-renderer` builds the folder for iOS, `dist-card-renderer/`. Load `card.html` in a `WKWebView` with read access to the folder and to the cached images, then call:

```js
PromptCards.render(html, { '<media id, lower case>': '<image URL>' })
```

`version.json` holds a hash of the folder's contents.

### Snapshots

`card-snapshots/` compares screenshots of the server's golden files, in `PromptCards.Learning.UnitTests/Golden`. They match only in the Playwright Docker image that CI uses. After an intended change, run this from the repo root, and look at the new images before committing them:

```sh
npm --prefix web run build:card-renderer
docker run --rm --platform linux/amd64 -v "$PWD":/repo -w /repo/web \
  mcr.microsoft.com/playwright:v1.66.1-noble \
  npx playwright test -c card-snapshots/playwright.config.ts --update-snapshots
```

The image's version here and in `.github/workflows/web.yml` must match `@playwright/test`. An update of that package needs both changed, and perhaps new snapshots.

## API client

`src/api/schema.d.ts` is generated from `openapi/v1.json`. When the API's contract changes, `OpenApiDocumentTests` fails until that file is updated. From the repo root:

```sh
docker build -t promptcards-api -f src/Hosts/PromptCards.Api/Dockerfile .
docker run --rm -d --name promptcards-api -p 8080:8080 promptcards-api
curl -s --retry 10 --retry-all-errors http://localhost:8080/openapi/v1.json \
  | jq 'del(.servers)' > openapi/v1.json
docker stop promptcards-api
npm --prefix web run generate:api
```

The generator is a separate package, `codegen/`, because it needs TypeScript 5.
