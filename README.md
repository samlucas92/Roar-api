# Roar API

ASP.NET Core and MongoDB backend for the Roar Swansea restaurant-booking pilot. The sibling `../RoarApp` repository contains the React client. Discovery uses GraphQL; account, booking and management writes remain REST.

## Projects

- `Roar/` — domain models, rules and service contracts with no ASP.NET Core or MongoDB dependency.
- `Roar.Web/` — controllers, HTTP view models, request identity, Google OAuth and the GraphQL boundary.
- `Roar.Mongo/` — MongoDB persistence mapping and implementations for discovery, booking, clashes, reviews and offers.
- `Roar.Tests/` — NUnit unit and API-host integration tests.

`Roar.slnx` is the build entry point. The read-only `/graphql` endpoint serves bounded discovery and availability queries; booking and restaurant-management writes remain REST endpoints under `/api`.

## Validate

```sh
dotnet restore Roar.slnx
dotnet build Roar.slnx --no-restore
dotnet test Roar.slnx --no-build
```

Set `ROAR_TEST_MONGO_CONNECTION` to an isolated MongoDB connection string to include the legacy-document and simultaneous-checkout persistence tests. They are skipped when it is absent.

## Run the full stack

With this repository and `RoarApp` checked out as siblings:

```sh
docker compose up --build -d
curl --fail http://localhost:8080/api/health
```

Open `http://localhost:8080`. `docker compose down` stops the stack while retaining the named MongoDB volume.

Optional Google credentials are read from `ROAR_GOOGLE_CLIENT_ID` and `ROAR_GOOGLE_CLIENT_SECRET`. The local callback is `http://localhost:8080/api/account/google/callback`.

To exercise real email locally, create an untracked `.env` beside `compose.yaml`:

```dotenv
ROAR_RESEND_API_KEY=re_...
ROAR_EMAIL_ENABLED=true
ROAR_EMAIL_FROM=bookings@your-verified-domain.example
ROAR_EMAIL_FROM_NAME=Roar
ROAR_EMAIL_RETRY_WORKER=true
```

Email is disabled by default. Set `Email__Enabled=true` only after Resend and a sender domain are ready. When enabled, account verification, account welcome, booking confirmation and cancellation messages are persisted in MongoDB before Roar calls Resend. A background worker retries failed or interrupted deliveries when `Email__RetryWorkerEnabled` is true. Verification records expire with their links, and email-outbox records expire after 30 days. Never commit the Resend key.

## Deploy the API to Render

`render.yaml` defines the Docker web service and `/api/health` health check. The repository-root `Dockerfile` also supports a manually created Render Docker service with the default Dockerfile path. In Render, create a **Blueprint** from this repository and enter the secret values when prompted.

| Render variable | Value |
| --- | --- |
| `Mongo__ConnectionString` | A MongoDB Atlas connection string for the Roar database user. |
| `Frontend__BaseUrl` | The production Vercel origin, for example `https://roar-app.vercel.app`. |
| `Cors__AllowedOrigins__0` | The same Vercel origin, with no trailing slash. |
| `Email__Enabled` | Use `false` until a verified sender domain is ready. |
| `Resend__ApiKey` | Leave unset while email is disabled; later use a sending-only Resend key. |
| `Email__FromEmail` | Leave unset while disabled; later use a sender on a verified domain. |
| `Google__ClientId` | Optional Google OAuth web-client ID. |
| `Google__ClientSecret` | Optional Google OAuth web-client secret. |

Render supplies `PORT`; the API binds to `0.0.0.0:$PORT` and honours Render/Vercel forwarded HTTPS and host headers. After the first deployment, verify:

```sh
curl --fail https://YOUR-RENDER-SERVICE.onrender.com/api/health
```

The production browser reaches the API through Vercel’s same-origin rewrite. If Google OAuth is enabled, add this exact authorised redirect URI in Google Cloud:

```text
https://YOUR-VERCEL-SITE.vercel.app/api/account/google/callback
```

Add the Vercel domain as an authorised JavaScript origin. Preview deployments are intentionally not allowed by the production CORS setting; add an explicit extra `Cors__AllowedOrigins__N` value only for a preview origin you trust.

The current restaurant dashboard is still a local-demo surface without venue-scoped staff authentication. Do not load real restaurant or diner data until that pilot security milestone is complete.

New to GraphQL? Start with `docs/graphql-guide.md`. See `docs/graphql-spike.md` for the technical evaluation and adoption decision. Follow `docs/deployment-setup.md` for the complete Vercel, Render, Atlas, Resend and Google environment setup.
