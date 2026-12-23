# Roar deployment and environment-variable setup

Updated 23 December 2026

## What is deployed where

```mermaid
flowchart LR
	U[Diner’s browser] --> V[Vercel: RoarApp]
	V -->|/api and /graphql rewrites| R[Render: Roar-api]
	R --> M[(MongoDB Atlas)]
	R --> E[Resend email API]
	R -. optional sign-in and calendar .-> G[Google OAuth]
```

- **Vercel** hosts the compiled React application.
- **Render** runs the ASP.NET Core API Docker container.
- **MongoDB Atlas** stores bookings, accounts and the email outbox.
- **Resend** sends verification, welcome, confirmation and cancellation emails when `Email__Enabled=true`.
- **Google OAuth** is optional and supports Google sign-in and Calendar clash checks.

All real credentials and production values belong in the Render dashboard. Do not put them in `render.yaml`, `.env.example`, `vercel.json`, a README, a commit, a screenshot or a chat message.

## Before starting

Both repositories must be committed and pushed:

```sh
cd /Users/samlucas/Documents/Roar/Roar-api
git status
git push origin master

cd /Users/samlucas/Documents/Roar/RoarApp
git status
git push origin master
```

`git status` should say the working tree is clean. Render and Vercel can deploy only commits that GitHub has received.

## 1. Set up MongoDB Atlas

If you already have an Atlas cluster for Roar, reuse it and create a dedicated Roar database user.

1. In Atlas, open the project and cluster.
2. Open **Database & Network Access** and create a database user.
3. Give that user only the database access Roar needs. Do not reuse your Atlas website login.
4. In Render, open the `Roar-api` service, choose **Connect**, then **Outbound**.
5. Copy every outbound CIDR range shown by Render.
6. Back in Atlas, add those ranges to the project’s **IP Access List**.
7. In Atlas, select **Connect → Drivers / Connect your application**.
8. Copy the `mongodb+srv://...` connection string and replace its username/password placeholders locally before pasting it into Render.

Atlas requires both a database user and an allowed source network. Render publishes the outbound ranges for each service; allow all ranges shown, because an instance can use any address in that set. Avoid `0.0.0.0/0`. If you temporarily use it to diagnose a connection, remove it and replace it with Render’s ranges immediately afterwards.

If the database password contains characters such as `@`, `:`, `/`, `?` or `#`, URL-encode the password in the connection string.

Official references: [Render with MongoDB Atlas](https://render.com/docs/connect-to-mongodb-atlas), [Render outbound IP ranges](https://render.com/docs/outbound-ip-addresses), [Atlas connection setup](https://www.mongodb.com/docs/atlas/connect-to-database-deployment/?interface=atlas-ui).

## 2. Set up Resend later (optional while email is disabled)

Skip this section for the first deployment and use `Email__Enabled=false`. Return here after you have a real sending domain.

1. Sign in to Resend and open **Domains**.
2. Add a sending subdomain you control, for example `mail.YOUR-DOMAIN`.
3. Add the DNS records Resend shows to your DNS provider.
4. Wait until Resend marks the domain verified.
5. Open **API Keys** and create a key with **Sending access**, restricted to that domain where possible.
6. Copy the key once and paste it directly into Render as `Resend__ApiKey`.
7. Choose a sender address on the verified domain, such as `bookings@mail.YOUR-DOMAIN`, for `Email__FromEmail`.

Roar uses the Resend HTTPS API, not SMTP. That is compatible with Render’s free web services.

Official references: [Resend API-key permissions](https://resend.com/docs/dashboard/api-keys/permissions), [Resend domain/DNS guidance](https://resend.com/docs/guides/dns/cloudflare).

## 3. Deploy the React app on Vercel

1. In Vercel, click **Add New → Project**.
2. Import the GitHub repository `samlucas92/RoarApp`.
3. Use these build settings:

| Setting | Value |
| --- | --- |
| Framework preset | Vite |
| Root directory | Repository root / blank |
| Install command | Vercel default |
| Build command | `npm run build` |
| Output directory | `dist` |

4. Do **not** add MongoDB, Resend or Google credentials to Vercel.
5. Do **not** set `VITE_API_BASE_URL` for production. The committed `vercel.json` keeps requests same-origin and forwards `/api` and `/graphql` to Render.
6. Deploy and copy the final production origin, for example `https://YOUR-VERCEL-SITE.vercel.app`.

The current Render API URL is `https://roar-api-e43g.onrender.com`, and both destinations in `RoarApp/vercel.json` point to it. If Render assigns a new URL later, update those two public destinations, commit, push and redeploy Vercel. The URL is routing information, not a secret.

Vercel environment variables are not required for the current production design. If you ever add a `VITE_...` variable, remember that Vite compiles it into browser JavaScript; it must never contain a secret.

Official references: [Vercel project settings](https://vercel.com/docs/project-configuration/project-settings), [Vercel environment variables](https://vercel.com/docs/environment-variables), [Vercel rewrites](https://vercel.com/docs/routing/rewrites).

## 4. Configure the Render service

For the existing manually created service:

1. Open **Render → Roar-api**.
2. Open **Settings** and confirm:

| Setting | Value |
| --- | --- |
| Branch | `master` |
| Root directory | Blank |
| Runtime | Docker |
| Dockerfile path | `./Dockerfile` |
| Docker build context | `.` |
| Health check path | `/api/health` |

3. Open **Environment**.
4. Add each variable in the table below. Enter the real values only in Render.
5. Choose **Save, rebuild, and deploy**.

If you create a Blueprint instead, `render.yaml` lists the same variable names with `sync: false`. Render prompts for their values; the values are not stored in Git.

## 5. Render variable checklist

Variable names are case-sensitive. ASP.NET Core uses a double underscore `__` for nested settings.

| Variable | Value to enter in Render | Secret? | Required? |
| --- | --- | --- | --- |
| `ASPNETCORE_ENVIRONMENT` | `Production` | No | Yes |
| `DOTNET_HOSTBUILDER__RELOADCONFIGONCHANGE` | `false` | No | Yes |
| `ASPNETCORE_FORWARDEDHEADERS_ENABLED` | `true` | No | Yes |
| `Mongo__ConnectionString` | Your complete Atlas `mongodb+srv://...` URI | **Yes** | Yes |
| `Mongo__DatabaseName` | `roar` | No | Yes |
| `Frontend__BaseUrl` | Your exact Vercel origin, with no trailing slash | No | Yes |
| `Cors__AllowedOrigins__0` | The same exact Vercel origin, with no trailing slash | No | Yes |
| `Email__Enabled` | `false` until a verified sender domain is ready; then `true` | No | Yes |
| `Resend__ApiKey` | Omit while email is disabled; later use your `re_...` sending-only key | **Yes** | Only when email is enabled |
| `Email__FromEmail` | Omit while disabled; later use a sender on your verified Resend domain | No | Only when email is enabled |
| `Email__FromName` | `Roar` | No | Only when email is enabled |
| `Email__RetryWorkerEnabled` | `false` while disabled; later `true` | No | Yes |
| `GraphQL__Enabled` | `true` | No | Yes for discovery |
| `Google__ClientId` | Google OAuth web-client ID | Treat as private configuration | Only for Google |
| `Google__ClientSecret` | Google OAuth client secret | **Yes** | Only for Google |

Do not add `PORT`. Render supplies it automatically and the API binds to it.

With `Email__Enabled=false`, Roar does not create email-outbox records or call Resend. Email/password registration and verification-email resend are temporarily unavailable, because Roar cannot safely verify ownership of an address. A signed-in account is required to book, so new diners must use Google while email registration is disabled; existing verified email accounts can still sign in. No confirmation or cancellation email is sent.

For the current production setup, `Frontend__BaseUrl` and `Cors__AllowedOrigins__0` should usually be identical. Use only the origin:

```text
https://YOUR-VERCEL-SITE.vercel.app
```

Do not include a path, hash, wildcard or trailing slash.

## 6. Optional Google sign-in and Calendar

You can deploy without Google initially, but only existing verified email/password accounts will be able to reserve while email registration is disabled. Leave both Google variables absent to disable Google sign-in.

To enable it:

1. Open Google Cloud Console and create or select a project.
2. Enable the Google Calendar API.
3. Configure the OAuth consent screen.
4. For a private pilot, keep the app in testing and add the authorised Google accounts as test users.
5. Create an OAuth client with application type **Web application**.
6. Add this authorised JavaScript origin:

```text
https://YOUR-VERCEL-SITE.vercel.app
```

7. Add this exact authorised redirect URI:

```text
https://YOUR-VERCEL-SITE.vercel.app/api/account/google/callback
```

8. Put the resulting client ID and secret into Render as `Google__ClientId` and `Google__ClientSecret`.
9. Rebuild and deploy Render.

The redirect URI must match exactly, including `https`, host, path and trailing-slash behaviour. See [Google’s web-server OAuth guide](https://developers.google.com/identity/protocols/oauth2/web-server).

Roar intentionally builds the OAuth callback from `Frontend__BaseUrl`, not from the Render service URL. Google therefore returns through Vercel’s `/api` rewrite, which keeps the short-lived OAuth correlation cookie on the same browser origin. Do not add the Render callback in place of the Vercel callback.

## 7. Deploy and verify

After saving Render variables, select **Manual Deploy → Deploy latest commit** if Render has not already started a deployment.

Check the backend directly:

```sh
curl --fail https://roar-api-e43g.onrender.com/api/health
```

Expected result:

```json
{"status":"ready"}
```

Then verify the public Vercel routes:

```sh
curl --fail https://YOUR-VERCEL-SITE.vercel.app/api/health
curl --fail https://YOUR-VERCEL-SITE.vercel.app/graphql \
	-H 'Content-Type: application/json' \
	--data '{"query":"{ discovery(day:\"2027-01-15\",skip:0,first:3){ totalCount } }"}'
```

Use an accepted future date for the GraphQL check.

With email disabled, test this order in the browser:

1. Search for a future restaurant date.
2. Sign in with Google or an existing verified email account.
3. Confirm checkout prefills the account name and email, then make and cancel a booking.
4. Confirm no email-outbox record or Resend call is created.
5. If Google is enabled, connect Calendar separately and exercise a free/busy clash.

After enabling email, additionally test account registration, verification, sign-out/sign-in, booking confirmation and booking cancellation emails.

## 8. What each variable problem looks like

| Symptom | Most likely setting |
| --- | --- |
| `/api/health` returns 503 | Atlas connection string, database user or Atlas IP access list |
| Vercel shows its own 404 for `/api/...` | `vercel.json` was not deployed or its Render destination is wrong |
| Browser says the origin is not allowed | `Cors__AllowedOrigins__0` does not exactly match the Vercel origin |
| Sign-in works but is lost immediately | Proxy/forwarded-header configuration or an old frontend deployment |
| Verification succeeds but no email arrives | Resend key, verified domain or `Email__FromEmail` |
| Resend returns 401 | Invalid/revoked key or a sending-only key restricted to a different domain |
| Google reports `redirect_uri_mismatch` | Google’s authorised redirect URI is not the exact Vercel callback above |
| `/graphql` returns 404 | `GraphQL__Enabled` is missing/false, or Vercel’s GraphQL rewrite has the wrong Render URL |
| Render says `Dockerfile: no such file` | Render is on an old commit, Root Directory is wrong, or Dockerfile Path is not `./Dockerfile` |

## Secret-handling rules

- Store production secrets only in Render’s Environment screen.
- Mark secret values as secret where the provider offers that option.
- Never prefix a secret with `VITE_`; Vite variables are browser-visible.
- Keep local `.env` and `.env.local` files untracked.
- Rotate a key immediately if it appears in Git, logs, screenshots or chat.
- A Git deletion does not erase a secret from history; rotate it even after removing the line.
- Use a Resend sending-only key and a dedicated MongoDB database user.
- After changing a Render variable, rebuild/redeploy so the running instance receives it.

Render’s official environment guide explains dashboard variables and `sync: false`: [Environment Variables and Secrets](https://render.com/docs/configure-environment-variables). The [Blueprint reference](https://render.com/docs/blueprint-spec) confirms that `sync: false` prompts for values without committing them.
