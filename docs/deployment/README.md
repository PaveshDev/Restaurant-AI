# Deploy RestaurantAI

Use one frontend host, one API, a private AI service and PostgreSQL. Use the matching environment templates here. Keep the completed files outside Git. Only the API origin belongs in Vite. Never upload the root development environment file to a frontend host.

## 1. Reserve addresses

Create Render PostgreSQL and both Render services in the same region. Create a Vercel or Netlify site for this repository. Record the stable production origins, without trailing slashes. Use a custom domain before printing permanent QR codes.

## 2. Render AI

Use a private Docker service with repository root unchanged. Set Dockerfile path to `./infrastructure/docker/ai-services.Dockerfile` and Docker build context to `./ai-services/restaurant-ai-agents`. Import the settings from `render-ai.env.example` with your values. The service listens on port 8000. Check `/health` on the private network. Use the internal service address for AI_SERVICE_URL. Both services must use the same randomly generated AI_SERVICE_API_KEY.

## 3. Render API

Use a Docker web service with repository root unchanged, Dockerfile path `./infrastructure/docker/backend.Dockerfile`, build context `.`, port 8080 and health path `/api/health/ready`. Import the completed render-api environment file.

- Replace the four YOUR_DB fields with Render PostgreSQL connection details. Use the Npgsql semicolon format in the template. Quote any password containing semicolons using Npgsql connection string quoting. Do not paste a postgres:// URI here.
- Set FRONTEND_URL to the exact production HTTPS site origin used by diners and staff. Set BACKEND_URL to the public Render API HTTPS origin without /api. Set AI_SERVICE_URL to the private HTTP service origin with port 8000.
- Generate independent high-entropy values for JWT_SECRET and BREVO_WEBHOOK_SECRET. Supply the Cloudinary and Brevo account settings only on the API.
- Start with one API instance and MIGRATE_ON_STARTUP=true. This applies EF migrations and seeds subscription plans. After readiness returns 200, disable the flag and redeploy. Back up before future schema upgrades and run migrations on one instance.
- Keep notification dry run enabled during testing. Verify the sender, configure the Brevo webhook at BACKEND_URL/api/webhooks/brevo with Bearer authorization using BREVO_WEBHOOK_SECRET, then set NOTIFICATIONS__DRYRUN=false when ready for actual delivery. BREVO_SMS_ENABLED=false blocks SMS. Leave phone verification disabled. Keep the API running for scheduled work.

## 4. Frontend

Import the frontend environment setting with VITE_API_BASE_URL equal to the public API origin followed by /api. Build again after changes. Vite embeds the value at build time.

| Host | Root or base | Build command | Output |
| --- | --- | --- | --- |
| Vercel | frontend | npm run build | dist |
| Netlify | frontend | npm run build | dist |

Use the Vite preset on Vercel. The included vercel.json and Netlify public/_redirects handle direct QR and login routes. Check browser cookie restrictions across domains when testing rewards. Prefer sibling subdomains of one domain for the app and API.

## 5. Verify before printing

An empty database contains no Lotus records. Register the owner at /register, configure the restaurant, menu and tables, then create staff at /staff. To retain existing records, plan a separate private database migration and review customer consent and queued messages first. Never publish a database backup.

Open /login and check authentication, order updates and images. Generate table links from Tables & QR using the production frontend origin. Scan a code from mobile data, open Rewards, and test one order through to payment. Retire all temporary tunnel and LAN cards before customer use.

## 6. Run a welcome-email-only rollout

Set `NOTIFICATIONS__WELCOMEEMAILONLYFROMUTC` on the API to an ISO 8601 UTC timestamp ending in Z. Keep it fixed across restarts. Both the queue worker and the periodic recovery scan hold older jobs and other automatic campaigns. Leave SMS disabled. Inspect the queue and consent records before choosing a cutoff that includes existing signups. Removing the cutoff can release pending campaigns.

Once the release with this setting is running, enable real delivery by setting `BREVO_ENABLED=true` and `NOTIFICATIONS__DRYRUN=false`. Email opt-in, quiet hours, reward validity, suppression and sending limits still apply. A returning visit does not create a second welcome offer. The recovery scan runs every ten minutes. Check provider events for final delivery.

For a local staff site connected to the same Neon database, set DATABASE_URL, PUBLIC_GUEST_URL (public HTTPS guest origin) and WELCOME_EMAIL_FROM_UTC in the private root environment. Use the Neon override only when real email delivery is intended. It uses the existing local AI service.

```sh
docker compose -f docker-compose.yml -f docker-compose.neon.yml up -d --build --no-deps backend frontend
```

The sandbox override points at separate local data. Avoid starting it in place of the Neon configuration. Keep one deployment responsible for live scheduled jobs. When moving to Render, switch QR traffic to the production origin and stop the local worker. Confirm that unsubscribe links reach the public API.
