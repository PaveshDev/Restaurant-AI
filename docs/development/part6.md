# Part 6 manual testing

The local Docker rehearsal uses a separate PostgreSQL database named `restaurantai_sandbox`. The API is on localhost port 5000, the staff and guest site on port 5173, and PostgreSQL on port 55432. Use the same computer for both browser windows. Brevo is disabled and notification dry-run is forced. QR and referral signup work with optional SMS verification switched off. The AI worker can contact the configured Gemini service, so use synthetic data.

## Walkthrough

1. Open [Sign in](http://localhost:5173/login) and use the owner account from the ignored local file `.env.manual`. The prepared Cinnamon Table workspace has a Colombo branch, Table 1, three dishes, a 40-point lime juice reward, one point per LKR 10 and a five-point redemption bonus. The sandbox uses LKR. See the [restaurant walkthrough](restaurant-service.md). All settlement happens at the till.
2. Open SCAN_URL from that file in a separate private window, or find the guest URL under Tables & QR. Browse the menu, choose Join for rewards and claim the offer with a fictional name, a fresh Sri Lankan number, a test email and a birthday. Save the reward code. Choose marketing channels independently.
3. In the same guest tab, order vegetable kottu. Take the table in Table service. Use Kitchen to advance to Ready, then acknowledge, collect and mark served. If needed, link an anonymous ticket with the visit code before payment. Request the bill, open a shift in Cashier, review the bill and record payment. A single LKR 900 dish earns 90 points at the demo rate.
4. Open Rewards. Look up the guest by phone or code. Read the terms, apply the discount at the till, then redeem. A second redemption must fail. Check the 95-point balance and exchange 40 points for the lime juice code. A manager can void a redemption with a reason, which cancels the code and reverses the bonus if the balance permits.
5. Issue a wallet link. Open it in a guest window, copy the referral link and sign up as a new friend with a different email and number. The friend receives a code. Reload the original wallet after the friend pays or redeems to see the referrer discount. Replacing or revoking a wallet link invalidates that URL.
6. Check Analytics and download the CSV. Use Staff to invite a manager or staff member. Deliver the one-time link privately. It expires after 24 hours. Password reset links expire after 30 minutes. Dry-run deliberately delivers no reset emails.
7. As the owner, test export and anonymisation only on a disposable guest. Confirm that the old wallet fails and financial totals persist. Use the local platform account to test suspension on a disposable tenant. Restore access when finished.

## Rehearsal commands

From the repository root, use the existing .NET 8 SDK, Docker Desktop and the AI worker virtual environment. The sandbox preparation command creates an empty sandbox from the EF model and seeds plans. It cannot upgrade an existing schema. On a fresh machine, initialize local secrets first with `python scripts/development/configure-local.py --init`.

```powershell
dotnet build backend/RestaurantAI.sln
docker compose -f docker-compose.yml -f docker-compose.sandbox.yml up -d --build --wait
ai-services/restaurant-ai-agents/.venv/Scripts/python.exe scripts/development/test-sandbox.py
python scripts/development/check-restore.py
```

The test adds synthetic workspaces each time. The restore check saves a sensitive archive under ignored `backups/`, restores to a uniquely named temporary database, compares totals and drops only that temporary database. Run during a quiet interval. Schedule encrypted backups and alerts separately on the deployment host.

For a fresh sandbox or a host development session, run `ai-services/restaurant-ai-agents/.venv/Scripts/python.exe scripts/development/sandbox.py` before starting the Docker app services. This prepares the database and starts the three host applications. Stop the host session before using those ports for Docker. Pass `--create-superadmin` to prepare the sandbox and create a local platform account using hidden password input. For an explicitly selected deployment database, the equivalent API command is `dotnet RestaurantAI.API.dll --create-superadmin` with ADMIN_EMAIL and ADMIN_PASSWORD supplied to that process through a private environment. Never store those platform values in a build image.

## Migration review

The generated migration is `Part6_LoyaltyReferralsAnalytics`. The preceding SriLankaPhoneRegion migration changes the default for future rows. Review existing tenant regions and phone identities separately. Generate SQL for review with the command below. Production rollout requires a verified backup, an upgrade rehearsal on an isolated clone, and an approved deployment window.

```powershell
dotnet ef migrations script Part5_LifecycleMessaging Part6_LoyaltyReferralsAnalytics --project backend/src/RestaurantAI.Infrastructure --startup-project backend/src/RestaurantAI.API --output part6-review.sql
```

## Local verification on 25 December 2026

- The .NET suite passed 55 unit, 16 integration and 5 architecture tests. All 10 Python tests passed. Frontend lint, type checking and the production build passed. EF reported no pending model differences.
- The Docker sandbox passed the PostgreSQL guest journey including parallel redemption and payment attempts, ledger reversal, catalogue exchange, cross-tenant denials, referral qualification, analytics and anonymisation. A local backup restored into a fresh database and matched all five aggregate checks.
- Browser checks covered mobile, tablet and desktop widths, keyboard submission, staff invitations, rewards, wallet and friend signup. A burst with eight workers completed 40 QR and menu requests successfully with a measured 95th percentile of 2.2 seconds on the development machine. Repeat under the expected pilot load.

## Launch checks still open

- Verify the upgrade path and rollback on a disposable Neon branch, including tenant-specific settings and existing data.
- Provision HTTPS, a production secret store, scheduled encrypted backups, off-host alerting and a recovery owner. Check API readiness at `/api/health/ready`, worker health at `/health` on the private network, application error events and failed jobs.
- Test password recovery with a controlled mailbox. Review sender identity, SMS availability, country rules and opt-out processing. Validate privacy contact and retention terms with the pilot restaurant.
- Complete the security review, including bearer-link handling, exported data, session revocation and residual identifiers in staff-entered text. Treat the public privacy page as a draft until the operator approves it.
- Agree on hosting and billing responsibilities. The platform records plans and quotas. Online payment capture and subscription billing are out of scope.
- Follow the [pilot checklist](development-roadmap.md) with one restaurant before wider rollout.
