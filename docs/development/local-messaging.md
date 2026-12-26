# Run Part 5 locally

Use a private development database and test tenant. Rotate any credentials previously pasted into chat. Use .NET 8, EF tooling, Node/npm and Python with the worker's .venv and requirements installed. Run npm install inside frontend. Start from the repository root for commands below.

## Persistent local settings

Run `python scripts/development/configure-local.py` in a private terminal. Blank answers preserve existing settings. The helper initializes missing JWT, internal AI, PostgreSQL and webhook secrets. Use `--init` for local defaults without prompts.

- The root `.env` supplies the Development API, EF tools, Python worker and Docker Compose. Enter a Neon URI through the helper to convert it to an Npgsql connection string with VerifyFull and required channel binding. Direct edits to DATABASE_URL require Npgsql format. A blank value selects local PostgreSQL with POSTGRES_PASSWORD. Start it with `docker compose up -d postgres` for host development.
- Set GEMINI_API_KEY and GEMINI_MODEL for the worker. The helper creates frontend/.env for public URLs. Restart processes or recreate containers after changes.
- Enter BREVO_API_KEY, BREVO_SENDER_EMAIL, BREVO_SMS_SENDER and an independent random BREVO_WEBHOOK_SECRET through the prompts. NOTIFICATIONS_ALLOWED_RECIPIENTS takes comma-separated email addresses and E.164 phone numbers. The helper always restores Notifications:DryRun=true. Configure a public HTTPS BACKEND_URL for live links and a reachable FRONTEND_URL for order tracking.

## Manual database update

Check the target before executing. The API never applies application migrations. Part 4, BrevoNotificationLog and Part 5 are ordered migrations. To stop at Part 4 use the first command. The second applies all pending migrations through Part 5. Run only the second if ready for all three.

```sh
dotnet ef database update Part4_OrdersFeedback --project backend/src/RestaurantAI.Infrastructure --startup-project backend/src/RestaurantAI.API
dotnet ef database update Part5_LifecycleMessaging --project backend/src/RestaurantAI.Infrastructure --startup-project backend/src/RestaurantAI.API
```

After migrations, set these values in the root .env to enable the worker in dry-run mode.

```sh
BREVO_ENABLED=true
NOTIFICATIONS__DRYRUN=true
```

Launch with `./scripts/development/run-local.ps1` in PowerShell or `bash scripts/development/run-local.sh`. Each service has its own process. Stop with Ctrl+C. Check localhost ports 5173 (staff portal), 5000 (API and Development Swagger), 8000 (AI). Avoid running two copies. The Development API may seed demo data. Hangfire initializes its own restaurant_jobs schema when enabled. With BREVO_ENABLED=false the server stays off and due records wait. Let dry-run consume outstanding work before switching modes. Leave phone verification off during dry runs because a simulated OTP cannot verify a guest.

## Manual smoke test only

Use a disposable development tenant, no unrelated due jobs, and only your own two allowlisted destinations. Confirm an active plan, available quota, welcome templates enabled, consent if already a customer, and a time outside quiet hours. Verify regional requirements in [Brevo integration](../integrations/brevo-integration.md). Provide TEST_EMAIL, TEST_PHONE and a current owner or manager STAFF_ACCESS_TOKEN privately as process environment variables. The smoke script connects to the local API only. Do not put tokens on the command line.

1. Stop the API. Set `NOTIFICATIONS__DRYRUN=false` and restart. This also enables the worker for allowlisted recipients.
2. Run `python scripts/development/brevo-smoke-test` and type SEND only when ready. It checks server dry-run, refuses CI, and requests one saved welcome email and one SMS with sample data, without retries. Policy can block either. A request error ends the test. Review the log before attempting anything else. Sent indicates provider acceptance. Check both devices and delivery callbacks.
3. Restore `NOTIFICATIONS__DRYRUN=true`, restart and clear temporary test variables.

## Webhook tunnel test

Use an HTTPS tunnel to localhost:5000 with request capture disabled. For example, run `ngrok http 5000 --inspect=false` on a private test instance. Limit the public ingress to /api/webhooks/brevo and, for email confirmation testing, /api/public/unsubscribe/. Never expose the dashboard or Swagger. Enter the HTTPS callback URL with path /api/webhooks/brevo in Brevo's transactional webhook settings. Configure bearer authentication using the same BREVO_WEBHOOK_SECRET. Select delivery, bounce, complaint and unsubscribe events for the relevant channels.

An unauthenticated POST with an empty JSON object should return 401. Use Brevo's test feature with authentication to check for 204. An unknown ID deliberately changes nothing. For an end-to-end check use the manual smoke delivery, verify Delivered in Messaging, replay the same event and verify unchanged state. Use a separate disposable tenant to test suppression. Only a matching provider ID can change consent. Disable the tunnel afterward.

## Lotus sandbox welcome email

The sandbox Compose override defaults to disabled delivery. To test real welcome email, set
`SANDBOX_WELCOME_EMAIL` to a single inbox you control in the ignored root .env,
`SANDBOX_WELCOME_ENABLED=true` and `SANDBOX_WELCOME_DRYRUN=false`.
Use the verified Brevo sender, API key and webhook secret described above. Recreate the backend
with both Compose files. Only the specified address at Lotus Grove can receive welcome email.
To also test SMS, set `SANDBOX_WELCOME_PHONE` to one E.164 number and
`SANDBOX_SMS_SENDER` to a Brevo sender of up to 11 alphanumeric characters.
Leaving the phone blank disables SMS. Each channel checks its own consent and destination.
Matching queued welcome messages may also be processed. Other recipients and message
types remain unsent. Quiet hours defer welcome delivery. Returning guests do not receive a
second welcome reward. Local unsubscribe links work only on the computer running the sandbox.
Set SANDBOX_WELCOME_ENABLED=false and recreate the backend to stop the worker.

Keep the public HTTPS URL and sender requirements for general delivery. Never use the sandbox
database for a public campaign.
