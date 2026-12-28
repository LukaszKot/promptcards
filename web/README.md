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
```

Run `npx playwright install chromium` once to get the browser. `npm run e2e` needs a build with the settings from the "Build for the smoke test" step in `.github/workflows/web.yml`.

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
