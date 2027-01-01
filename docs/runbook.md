# Runbook: when something is wrong in production

One page for an incident. The details live in [`deploy.md`](deploy.md) (the server), [`ios-release.md`](ios-release.md)
(the app) and [`telemetry.md`](telemetry.md) (what the logs hold). Prod is `rg-hoss-prod`, the app `ca-hoss-web-prod`.

```bash
RG=rg-hoss-prod APP=ca-hoss-web-prod
FQDN=$(az containerapp show -g $RG -n $APP --query properties.configuration.ingress.fqdn -o tsv)
```

## How you hear about it

The prod alerts ([deploy.md](deploy.md#uptime-and-error-alerts)) email the address in the repository secret `BUDGET_ALERT_EMAIL`, and email
again when the condition clears:

| Email | Means | Go to |
|---|---|---|
| **Hoss prod is down** (`alert-hoss-down-prod`) | `/health/ready` failed from 2 of 3 test locations | [The site is down](#the-site-is-down) |
| **/api 5xx answers** (`alert-hoss-api-5xx-prod`) | more than 5 server errors on `/api` in 10 minutes | [Errors on the API](#errors-on-the-api) |
| **server exceptions spike** (`alert-hoss-exceptions-prod`) | more than 10 exceptions in 10 minutes | [Errors on the API](#errors-on-the-api) |

**The site-down alert needs the uptime test, which is off until the repository variable `AVAILABILITY_TEST` is `true`**
(the owner turns it on before App Store submission; [deploy.md](deploy.md#uptime-and-error-alerts)). While it is off, a
site that is down sends **no** email: a dead app answers nothing, so it records no 5xx and no exceptions either. The two
error alerts work either way, for a site that is up but failing.

Also: a player's note in the [feedback inbox](deploy.md#the-feedback-inbox), a red **CD - Deploy** run, or a TestFlight
tester. No email at all while the site is plainly down? Check the secret `BUDGET_ALERT_EMAIL` is set, `AVAILABILITY_TEST` is
`true` (unset, the uptime test and the site-down alert are off), and the action group `ag-hoss-owner-prod` exists (Azure Monitor → Alerts → Action groups).

## The site is down

1. **Which half is down.** `/health/live` answers while the process runs and never touches SQL; `/health/ready` reads
   the event store (`src/Hoss.Web/Health.cs`).
   ```bash
   curl -s -o /dev/null -w 'live %{http_code}\n'  "https://$FQDN/health/live"
   curl -s -o /dev/null -w 'ready %{http_code}\n' "https://$FQDN/health/ready"
   ```
   - live 200, ready 503: the app runs but can't reach the database. Go to [The database](#the-database-is-resuming-or-unavailable).
   - live fails too (000, 502, 504): the app is not running. Go on.
   - both 200: it recovered (a restart); the alert's "resolved" email follows. Check the logs for why.
2. **The revision.** Is the latest revision running and healthy, and is it the image you expect?
   ```bash
   az containerapp revision list -g $RG -n $APP -o table   # Active, Running/Healthy, replicas, created
   az containerapp show -g $RG -n $APP --query 'properties.template.containers[0].image' -o tsv
   ```
   Stuck `Activating`, `Failed`, or 0 replicas (prod keeps one): read the logs.
3. **The logs.**
   ```bash
   az containerapp logs show -g $RG -n $APP --type console --tail 200      # the app
   az containerapp logs show -g $RG -n $APP --type system --tail 50        # probes, pulls, restarts
   ```
   The usual causes are listed in [azure-setup-walkthrough.md](azure-setup-walkthrough.md#wait-for-healthready-did-not-answer-200-after-20-attempts):
   a missing database user (`Login failed`), stale generated code (`AssertAllPreGeneratedTypesExist`), an image pull
   error. In Application Insights (Logs, `appi-hoss-prod`) the saved queries
   [`request-failures.kql`](telemetry/request-failures.kql) and [`slow-requests.kql`](telemetry/slow-requests.kql)
   (also panels of the telemetry dashboard) show what failed.
4. **Did a deploy just roll?** Actions → CD - Deploy: if the outage started with a roll, [roll back](#roll-back-the-server)
   first and diagnose after. If nothing rolled, restart the revision once:
   `az containerapp revision restart -g $RG -n $APP --revision <name>`.
5. **Azure itself?** [Azure status](https://azure.status.microsoft) and Service Health in the portal (Container Apps,
   SQL Database, eastus2).

## Errors on the API

1. Which routes and codes: run [`request-failures.kql`](telemetry/request-failures.kql) in Application Insights; for
   exceptions, `exceptions | where timestamp > ago(1h) | summarize count() by type, outerMessage | order by count_ desc`.
2. **503 `DatabaseUnavailable`** in numbers: the database, below. A handful during a failover clears by itself.
3. **500s on one route after a deploy:** roll back, then reproduce with a failing test (CLAUDE.md, Bugs).
4. **429 `TooManyRequests`** (rate limits, [ADR 0012](decisions/0012-rate-limits.md)): only while the `RateLimits` flag
   is on (the default: production enforces them; staging and dev switch it off). `traces | where customDimensions.CategoryName == "Hoss.RateLimits" | summarize count() by tostring(customDimensions.Limit), bin(timestamp, 1h)`
   shows which limit and how often (with the flag off these lines are the would-be refusals). One `Client` tag over and
   over is one caller; many tags on one limit (or on an `overall` one) is real demand, so raise the number in
   `RateLimitRules`. `Live per client at once` is one address holding 30 live connections (tabs or apps). To stop
   refusing at once, switch the flag off (docs/feature-flags.md): it takes effect within about five minutes, no deploy.
5. **Given-up messages** (a game stuck waiting): one Error line "was given up" per message whose tries ran out, category
   `Hoss.GameMessageRetries`, with `MessageType` and `GameId`. The server sends that game its change again by itself once the
   database answers (`LostGameMessages`: an Information line when it has), so look at the database first. A table is stuck
   if its last line is not that one:
   - an Error "keeps losing its messages": given up after about ten minutes, a bug or a damaged game rather than an outage.
   - nothing more after "was given up", or only the Warning "cannot be read yet": the database is still out, or the server
     stopped meanwhile (a deploy) and forgot it.

   A restart tries every waiting bot once more (`BotRecovery`).

## Too many players

The game is slow for everyone and the database's DTU is near 100%: turn new tables away until it calms down (games in
play go on), or move the servers up a size. The two settings, the numbers to start with and how to clear them:
[`table-limits.md`](table-limits.md). No deploy needed; it takes about five minutes to arrive.

## Roll back the server

Redeploy an earlier image (every `main` deploy pushed `hoss-web:<sha>`), [deploy.md](deploy.md#how-a-deploy-runs):

```bash
az acr repository show-tags -n "$(az acr list -g $RG --query '[0].name' -o tsv)" --repository hoss-web --orderby time_desc --top 10 -o table
gh workflow run deploy.yml -R david-acm/hoss --ref main -f image_tag=<full 40-character sha>
# emergencies only, when CI on that commit can't be confirmed: add -f skip_ci_wait=true
```

The roll takes a few minutes and ends with the API smoke test. Players in a game reconnect to their seat
(`ReconnectModal`). Then fix forward with a PR; the next merge deploys over the rollback. **Database changes do not roll
back**: Polecat and Wolverine only add tables and columns, so an older image runs on a newer schema. Data mistakes are
undone with a point-in-time restore to a **new** database (7 days on Basic,
[deploy.md](deploy.md#rolling-back-to-serverless)), never by deleting events.

## The database is resuming or unavailable

Prod's database is **Basic**: always on, it never pauses ([deploy.md](deploy.md#database-sku-and-replicas)).

```bash
SQL=$(az sql server list -g $RG --query '[0].name' -o tsv)
az sql db show -g $RG -s $SQL -n sqldb-hoss --query "{status:status, sku:currentSku.name}" -o table
az sql db list-usages -g $RG -s $SQL -n sqldb-hoss -o table      # Basic holds 2 GB
```

- `Online` but `/health/ready` is 503: a failover in progress (seconds; the app's connect retries ride it out) or a
  firewall/login change. Logs show the SQL error number.
- `Paused` / `Resuming`: only a serverless database does this (dev, or prod after a [rollback to
  serverless](deploy.md#rolling-back-to-serverless)); it resumes on the next connection within about a minute, and the
  page shows "The game server is busy" meanwhile. A free-offer database paused for the rest of the month stays paused:
  move it off the free offer ([deploy.md](deploy.md#leaving-the-free-offer-prods-one-time-move-to-basic)).
- Near 2 GB or DTU pinned at 100%: scale to Standard S0 (an infra change; the owner decides).

## A bad iOS build

The app talks to the same server, so a server problem is fixed above; this is for a build that is wrong itself.

- **TestFlight only** (internal testers): in App Store Connect → TestFlight, open the build and **Expire Build**.
  Testers can no longer install or open it; a fixed build goes out with the next merge (or run **iOS release
  (TestFlight)** by hand). To stop a release that has not uploaded yet, cancel its run before the upload step
  ([ios-release.md](ios-release.md#releasing)).
- **In the App Store:**
  1. With a **phased release** running, **Pause Phased Release** (App Store Connect → the version → Phased Release for
     Automatic Updates). It stops automatic updates for up to 30 days; people can still update by hand.
  2. Ship the fix as a new version and ask for an **expedited review** (App Store Connect → Contact Us → App Review →
     Request an Expedited App Review), saying what is broken for players.
  3. Last resort: **Remove from Sale** (Pricing and Availability). New installs stop; people who have it keep it.
  4. An older build cannot be re-released: the way back is always a new build.
- **Keep the released build's requests working** while it is installed ([ADR 0009](decisions/0009-app-api-compatibility.md)).
  Once `contracts/app-live` is `on`, CI fails a PR that breaks a request of the build in
  `contracts/app-api.released.json`; a server rollback must not go back past a compatibility route that build needs
  either. When you ship a fix build, record its baseline ([ios-release.md](ios-release.md#releasing), step 6).

## Who to contact

- **The owner** (david-acm on GitHub) decides on rollbacks of infrastructure, data, and anything App Store; the alert
  emails go to the `BUDGET_ALERT_EMAIL` address. The public support contact players see is on `/support`
  (`OwnerDetails.cs`).
- **Azure:** the portal's Help + support → Create a support request (the subscription's support plan decides the
  response time).
- **Apple:** App Store Connect → Contact Us (App Review, expedited reviews, TestFlight).
- After an incident: a GitHub issue with the timeline, the cause and the fix, and a regression test where code was at fault.
