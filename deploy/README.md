# Deploy

One host, four containers: `postgres`, `migrate` (one-off), `api` and `web` (nginx serving the website and proxying `/api`).
This is a starting template: fill in your own settings. The images are runtime-only, so nothing is compiled on the server. You publish on a machine that can reach nuget.org and the public `Nullref.*` feed (`https://nuget.nullref.io`), then copy the output across.

**Status: not yet run end to end.** The compose file, Dockerfiles, `nginx.conf` and `publish.bat` have not been built or started as written here. `publish.bat` is a Windows script.

## Steps

1. On a machine that can reach the feed: `deploy\publish.bat`. It publishes the API, migrations and demo-data runner, runs
   `npm run verify` and copies the website build, all into `deploy\out\`.
2. Copy `deploy\out\` to the server. Copy `.env.example` to `.env` and fill it in (`POSTGRES_PASSWORD`, `JWT_SIGNING_KEY`,
   `SITE_BASE_URL` are required; compose refuses to start without them).
3. `docker compose up -d --build`. `migrate` runs first and must succeed before `api` starts.
4. Demo data, on a new or throwaway database only: `docker compose --profile demo run --rm --build seed`. **This erases everything in the database first.** Every account then signs in with
   `Demo-pass-2026` (`admin@example.test`, `billing@example.test`, `payroll@example.test`, `approver1@example.test` ...,
   `<first>.<last>@example.test` for clinicians). Running it again wipes and regenerates the data.
5. Without demo data there are no accounts. Create the first Admin directly in the database (an `app_user` row with a hash from
   `PasswordHasher`), or run the seed on a throwaway database to see the shape first. There is no sign-up and no password reset:
   an Admin sets passwords.

## Things to know

- **Front the site with TLS.** `web` listens on plain HTTP (`WEB_PORT`). Terminate TLS in front of it (a load balancer, or an outer
  nginx/Caddy); the approval link carries a bearer token and must only travel over HTTPS.
- **The proxy must be the only way in.** The API rate-limits per client address and trusts `X-Forwarded-For`; `nginx.conf` sets it
  from the real peer. Do not publish the API container's port.
- **Approval tokens stay out of logs.** nginx logs use a redacted URI for `/approve/<token>` and `/api/v1/approval-link/<token>`; the
  API redacts the same path in its own logs. If you put another proxy in front, give it the same treatment.
- **One API instance runs jobs.** The daily approval reminder and the HireHub poll run inside the API with no leader election.
  Scale to two instances only after setting `RecurringJobs__Enabled=false` on the second.
- **Messages start in capture mode.** Every email and text is stored and shows in each person's in-app inbox (`/messages`), but nothing is
  sent until `NOTIFICATION_MODE=Live` and a provider is configured: `SMTP_HOST`, `SMTP_USERNAME`, `SMTP_PASSWORD` and `SMTP_FROM_ADDRESS` for
  email (Amazon SES works as plain SMTP), and `TWILIO_ACCOUNT_SID`, `TWILIO_AUTH_TOKEN` and `TWILIO_FROM_NUMBER` (or a messaging service SID)
  for texts. Addresses at `example.test` are never sent to. Set `TWILIO_STATUS_CALLBACK_URL` to
  `https://<site>/api/v1/integration/twilio/status` so delivery reports reach the app. US texts need an approved A2P 10DLC registration.
- **Invoice PDFs need a font.** `Dockerfile.api` installs `fonts-liberation`; remove that line and PDF rendering fails on Linux.
- **Placement endpoint.** `POST /api/v1/integration/placement` is off until `INTEGRATION_API_KEY` (32+ characters) is set. HireHub's
  change poll is off until `HIREHUB_ENABLED=true`, a base URL and a token are set.
- **Backups.** The only state is the `pgdata` volume. Back it up (`pg_dump`) on a schedule; invoices and issued numbers live there.
