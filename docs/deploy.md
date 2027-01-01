# Deploying Hoss to Azure

Hoss runs as one container app on Azure Container Apps, with Azure SQL as its only store
(Polecat events and documents, plus the Wolverine outbox). Everything lives in one resource
group, except the feature-flag store that prod and dev share (`rg-hoss-shared`, [feature flags](feature-flags.md)). `.github/workflows/deploy.yml` (**CD - Deploy**) deploys production; its steps live in
`.github/workflows/deploy-azure.yml`, which **Deploy to dev** (`deploy-dev.yml`) reuses to put any
branch on a separate [dev site](#the-dev-environment). **Load test (staging)** (`load-test.yml`) reuses it too, to put a
short-lived copy of prod's shape up for one load run and delete it afterwards ([staging and load tests](#staging-and-load-tests)).

The setup follows farkle's (same OIDC app registration, its own subscription, Container Apps,
Bicep, `DEPLOY_ENABLED` gate), but it is smaller. Hoss has no persistent/disposable split,
no Key Vault, no passwords, no AVM modules and no approval gate: one deploy workflow instead of four, gated on
the commit's CI being green.

## What gets deployed

| Resource | Name (prod) | Notes |
|---|---|---|
| Resource group | `rg-hoss-prod` | Holds everything. Deleting it removes Hoss completely. |
| User-assigned identity | `id-hoss-prod` | The app's only credential: it pulls the image (AcrPull) and logs in to SQL. |
| Log Analytics | `log-hoss-prod` | Container logs and Application Insights data. Retention is 30 days (`AppEvents` 90, [telemetry.md](telemetry.md#launch-scorecard)), with a 0.5 GB/day cap. |
| Application Insights | `appi-hoss-prod` | Workspace-based, on `log-hoss-prod`. The app gets its connection string as the secret env var `APPLICATIONINSIGHTS_CONNECTION_STRING`; see [`telemetry.md`](telemetry.md). |
| Container registry | `crhossprod<suffix>` | Basic SKU, admin user off. Images are built in it by `az acr build`. |
| SQL logical server | `sql-hoss-prod-<suffix>` | **Entra-only auth.** The deploying identity is the Entra admin. Firewall: "allow Azure services". |
| SQL database | `sqldb-hoss` | `S0` (Standard, 10 DTU, 250 GB, always on); see [Database SKU](#database-sku-and-replicas). |
| Container Apps environment | `cae-hoss-prod` | Consumption plan. |
| Container app | `ca-hoss-web-prod` | External ingress on 8080 (WebSockets/SignalR work). Sticky sessions. One replica, [always on](#always-on). Its setting `Api__Address`, the app's own `https://<fqdn>/`, is where the pages, which run in the app, call its API and game hub; Bicep fills it in. |
| App Configuration | `appcs-hoss-<suffix>` in `rg-hoss-shared` | The [feature flags](feature-flags.md). **Free** tier, one store shared by prod (no label) and dev (label `dev`), local auth off: the app's identity reads it with App Configuration Data Reader, its endpoint is the setting `AppConfiguration__Endpoint`. |
| Budget | `hoss-budget-prod` | Emails at 80% and 100% of $30/month. Only created if the repository secret `BUDGET_ALERT_EMAIL` is set. |
| Uptime and error alerts | `webtest-hoss-ready-prod`, `alert-hoss-*-prod`, `ag-hoss-owner-prod` | Prod only, only if `BUDGET_ALERT_EMAIL` is set: an availability test on `/health/ready` (off until `AVAILABILITY_TEST=true`) and three alert rules emailing that address. See [Uptime and error alerts](#uptime-and-error-alerts). |

The files involved:
- `infra/main.bicep` is the subscription-scope template. It creates the resource group and calls the module.
- `infra/modules/workload.bicep` holds the resources; `infra/modules/alerts.bicep` the uptime and error alerts.
- `infra/env/prod.bicepparam` holds the parameters. Most of them come from repository variables.
- `infra/sql/grant-app-identity.sql` creates the app's database user.
- `Dockerfile` is a multi-stage .NET 10 build of `src/Hoss.Web`.

### Why these choices

- **Its own registry, not farkle's.** A Basic ACR costs about $5/month. Sharing farkle's would need
  a cross-resource-group AcrPull assignment, and it would tie Hoss to farkle's persistent
  resource group and its teardown automation. With its own registry, deleting `rg-hoss-prod`
  removes everything, and nothing in farkle changes.
- **No Key Vault.** The app has one secret, the [feedback inbox](#the-feedback-inbox) key, which
  goes from a GitHub Actions secret to a Container Apps secret. The connection string names the
  server and the identity's client ID (`Authentication=Active Directory Managed Identity`), so it is
  a plain setting, not a secret.
- **Raw resources instead of AVM modules.** There are only nine resources. Farkle's incident
  history is mostly about AVM defaults: HA on, public access off, a wrong threat-protection name.
- **The database user is created with `WITH SID = <client id>, TYPE = E`** rather than
  `FROM EXTERNAL PROVIDER`. When a service principal runs `FROM EXTERNAL PROVIDER`, the SQL
  server has to look the name up in Microsoft Graph, which needs a server identity with the
  Directory Readers role. An Entra app's SQL SID is just its client ID, so no lookup and no
  directory role is needed.

## Database SKU and replicas

Prod's sizing is in `infra/env/prod.bicepparam`: an **`S0`** database (Standard, 10 DTU) and **one app
replica that is always on** (`minReplicas` 1, [below](#always-on)). The repository variables `DATABASE_SKU` and
`MIN_REPLICAS` override them when set; unset, the file decides. With `MIN_REPLICAS=0` the app scales to zero after **an
hour without traffic** (`scaleToZeroAfterSeconds = 3600`, unused while it is always on). Dev's sizing is fixed in `infra/env/dev.bicepparam` (free serverless database, 5-minute cooldown).

| Setting | Monthly cost (approx.) | Behaviour |
|---|---|---|
| **`S0` + `MIN_REPLICAS=1`** (prod) | ~$37-49 expected, ~$54 at most at today's size (see [below](#always-on)) | Always on, no cold start. The replica is billed at the idle rate in the seconds it is quiet enough ([A quiet server](telemetry.md#a-quiet-server)). |
| `S0` + `MIN_REPLICAS=0`, 1 h cooldown (prod until the move to always on) | ~$20 if it rarely runs, ~$54 if no hour passes without a request | The database never sleeps. The app stays up for an hour after the last request, then scales to zero; the next visit waits for the app's cold start (about 20 s), not for a database. |
| `FreeServerless` + `MIN_REPLICAS=0`, 5 min cooldown (dev; prod at first) | ~$5 (the registry) | The database pauses 15 minutes after the app has gone (fixed by Azure for the free offer), so the first request after idle pays the container start **plus** up to ~1 min of database resume. 100,000 vCore-seconds a month (about 55 hours online at 0.5 vCore); when they run out the database **pauses until next month**: no bill, but no game. |
| `Serverless` + `MIN_REPLICAS=0` | ~$5 + usage | Like the free offer, billed per vCore-second with no monthly cap. |
| `Basic` + `MIN_REPLICAS=0`, 1 h cooldown (prod until the move to S0) | ~$10-12 typical | The same, with a 5 DTU database: about 10 tables at once, against about 25 on S0. |

**Why prod moved to Basic.** On the free offer, a longer cooldown keeps the app running, and a running app
keeps the database online (Wolverine's durability agent polls it). An hour's cooldown after every visit
would spend the 100,000 vCore-seconds well before the month ends and pause prod until the 1st. Basic has
no allowance to spend and never pauses, so the cooldown can be long and the cold start is the app's alone.

Do **not** pair a serverless database with `MIN_REPLICAS=1` or a long cooldown: on `FreeServerless` that
uses up the free allowance in days, and on `Serverless` an always-online database costs roughly $190/month.

**Why prod moved to S0.** The staging load test of 2026-12-22 (wiki "Load test summary", [staging](staging.md))
saturated S0 at about 25 tables at once, card play about 1.5 s typical; Basic is good for about 10
([table limits](table-limits.md)). Both tiers are database-bound at these sizes: more app CPU changed nothing. S0 is the same always-on
DTU database, so the move is an in-place scale (below).

### Always on

Prod keeps its one replica running (`minReplicas` 1 in `infra/env/prod.bicepparam`). Scaling to zero saved little: an
hour without a single request was rare, and a replica above a minimum of 0 is
[never billed at the idle rate](https://learn.microsoft.com/azure/container-apps/billing#container-apps). With a minimum of 1
it is, in every second in which it handles no request, uses under 0.01 vCPU and receives under 1,000 bytes a second. Since
[the quiet server](telemetry.md#a-quiet-server) most quiet minutes do. And nobody waits about 20 s for a cold start.

**Cost of prod, worked out** (Azure's price list for `centralus`, January 2027). S0 database ~$15 flat; Basic registry ~$5;
Log Analytics / Application Insights within the 0.5 GB/day cap (cents at this traffic). The app (0.5 vCPU, 1 GiB):

| | vCPU, per vCPU-second | Memory, per GiB-second | This app, per hour | Per day |
|---|---|---|---|---|
| Active | $0.000024 | $0.000003 | $0.054 | $1.30 |
| Idle | $0.000003 | $0.000003 | $0.016 | $0.39 |

Each month starts with a free grant per subscription (180,000 vCPU-seconds and 360,000 GiB-seconds, shared with dev and
staging). An app that is always on uses it up in just over 4 days, whatever the rate, so a month costs about 26 days of it:

| Share of the time that counts as idle | The app, per month | Prod in all |
|---|---|---|
| none (also what an app that never gets an hour without traffic costs with `MIN_REPLICAS=0`) | $34 | $54 |
| 20% | $29 | $49 |
| 50% | $22 | $42 |
| 73% | $17 | $37 |
| all | $10 | $30 |

On 1 January 2027, 62 of the 75 minutes without a request (83%) were under both limits, and 73% of the 85 minutes read would
count as idle. That was one holiday midday. In two readings from the day before, 61% and 24% of the minutes had no request; if the
same 83% of those were under the limits, 50% and 20% would count. So the app costs **between $10 and $34 a month, probably $17 to
$29**, against about $34 before. What would make that wrong:

- Azure doesn't say how it measures the limits when it bills. The metrics are averages over a minute; the bill is by the second.
- An open page holds a WebSocket. If Azure counts that as a request being handled, a minute with a quiet table or a
  forgotten tab is active, though the metrics show no request in it.
- More traffic means fewer idle minutes. A change that makes the quiet server chattier can push it over the limit.

At today's traffic it can't cost noticeably more than before: an app that is never idle costs what one costs that never sleeps.
If visits became so rare that the app would sleep most of the day, `MIN_REPLICAS=0` would be the cheaper one again (row 2 of
the table above).

**Is the idle rate really billed?** Azure portal → Cost Management → Cost analysis, scope `rg-hoss-prod`, this month, **Group
by: Meter**, **Granularity: Daily**, filter **Service name: Azure Container Apps**. The idle rate has its own meters, `Standard
vCPU Idle Usage` and `Standard Memory Idle Usage`, beside the two `Active Usage` ones. A whole day of the four together says it at
a glance: about $1.30 means never idle, $0.84 half the time, $0.39 always. Two delays: free usage
[doesn't appear](https://learn.microsoft.com/azure/container-apps/billing#consumption-plan), so a month's first 4 or 5 days may show
little or nothing, and a day's cost takes [8 to 72 hours](https://learn.microsoft.com/azure/cost-management-billing/costs/understand-cost-mgt-data#cost-and-usage-data-updates-and-retention)
to arrive. If no idle meter shows after that, read `RxBytes`, `UsageNanoCores` and `Requests` again
([A quiet server](telemetry.md#a-quiet-server)).

**The budget** is still $30 a month, which an app that is always on passes even when it is idle most of the time, so its 80%
and 100% emails come every month. `monthlyBudgetAmount` in `infra/env/prod.bicepparam` raises it: at $60 the 80% email ($48)
would mean that the idle rate is hardly being billed.

**The way back** to scaling to zero after an hour, without a code change:

```bash
gh variable set MIN_REPLICAS -R david-acm/hoss --body 0
gh workflow run deploy.yml -R david-acm/hoss --ref main     # or wait for the next deploy: the variable is in the fingerprint
```

Deleting the variable (`gh variable delete MIN_REPLICAS -R david-acm/hoss`) and deploying again makes it always on again. Either
way the deploy applies the infrastructure and then rolls the image, so open tables reconnect twice instead of once.

`maxReplicas` is fixed at 1 because SignalR has no backplane. The cooldown (Container Apps'
[`cooldownPeriod`](https://learn.microsoft.com/azure/container-apps/scale-app#scale-behavior), default 300 s)
only applies to the step from the last replica to zero.

**Basic's limits, checked for Hoss** ([DTU resource limits](https://learn.microsoft.com/azure/azure-sql/database/resource-limits-dtu-single-databases);
S0, prod's, is the same always-on model with 10 DTU, 250 GB, 60 workers and 600 sessions):
2 GB of data, 5 DTU, 30 concurrent workers / logins, 300 sessions, HDD-backed storage, 7-day point-in-time
restore. Hoss stores small JSON events and snapshots plus Wolverine's envelope tables, a tiny fraction of
2 GB; one app copy holds a handful of pooled connections. The native `json` type Polecat uses is
generally available in Azure SQL Database at every compatibility level, with no tier restriction
([json data type](https://learn.microsoft.com/sql/t-sql/data-types/json-data-type#feature-availability)).
DTU, not space, is what limits Hoss (the load tests saturate the database long before the app), so prod moved to S0.
If S0's DTU sits near 100%, S1 is the next step.
The template accepts `S0`, `S1` and `S2` (Standard, 10 / 20 / 50 DTU) and a bigger app container (`webCpu`, memory
twice the vCPU in GiB). Staging measures them first ([staging](staging.md)); prod moves only on that evidence, by the
owner's decision: a change of the default in `infra/env/prod.bicepparam` (as for S0), or `DATABASE_SKU` for a
short-lived override.

**Moving between Basic and S0-S2** is an in-place scale of the same database (same server, name and data) done by the
Bicep step on the next deploy after the change merges; nothing else is needed. It ends with a failover of a few seconds;
requests in it get the 503 `DatabaseUnavailable` answer and the page retries. Going back down to Basic needs the data
under 2 GB.

### Leaving the free offer (prod's one-time move to Basic)

Azure SQL only changes a free-offer database's tier after its free limit is off, in a separate update that
has finished first ([free tier FAQ](https://learn.microsoft.com/azure/azure-sql/database/free-tier-faq#can-i-upgrade-to-a-larger-or-more-powerful-database),
[the documented two-step upgrade](https://learn.microsoft.com/azure/azure-sql/database/free-tier-upgrade-to-hyperscale)).
The deploy does both, in one run, before anything else changes:

1. **Leave the free database offer** (`infra/scripts/leave-free-tier.sh`): when the parameter file asks
   for a SKU other than `FreeServerless` and the database still has `useFreeLimit: true`, it runs
   `az sql db update --use-free-limit false` (which waits) and checks the flag is off; otherwise it does
   nothing. The database stays General Purpose serverless, now paid, for the minutes until step 2.
2. **Deploy infrastructure (Bicep)** scales it to Basic in place (the Basic branch of
   `workload.bicep` sends no serverless or free-offer property). Same server, same database name, same
   data: a scale, not a re-create. It ends with a failover of a few seconds; requests in it get the
   503 `DatabaseUnavailable` answer and the page retries.

If step 2 fails (for instance a database over 2 GB), the deploy stops with the database still paid
serverless (auto-pausing, billed per vCore-second) and nothing lost; fix the cause and re-run.
**Leaving the free offer is permanent for that database**: it can never return to it.

### Rolling back to serverless

Set the repository variables `DATABASE_SKU=Serverless` (not `FreeServerless`: a database can't rejoin the
free offer, and the template would ask it to) and **`MIN_REPLICAS=0`** (an app that is [always on](#always-on) never lets
the database pause: about $190 a month), and re-run CD - Deploy; the Bicep scales the same database
back to General Purpose serverless (32 GB, auto-pause after 15 minutes). Pair it with a short cooldown
again, or it bills for every hour the app runs: set `scaleToZeroAfterSeconds = 300` in
`infra/env/prod.bicepparam`. Data is never at risk in either direction: a tier change is an in-place scale,
and Azure SQL's automatic backups (point-in-time restore, 7 days, the default) cover any moment before or after
it (`az sql db restore --dest-name ... --time ...` restores to a **new** database beside the old one).

## Uptime and error alerts

What to do when one fires: [`runbook.md`](runbook.md). The alerts live in `infra/modules/alerts.bicep`, deployed for
**prod only** (`alertsEnabled` in `infra/env/prod.bicepparam`; dev's file sets it off) and only when
the repository secret `BUDGET_ALERT_EMAIL` is set: they email the same owner address as the budget, through one action group
(`ag-hoss-owner-prod`, Azure's common alert schema). No address is written anywhere in the repo.

| Resource | What it watches | Fires when | Severity |
|---|---|---|---|
| `webtest-hoss-ready-prod` | A standard availability test: `GET https://<app>/health/ready` from East US, South Central US and West US every 5 minutes, expecting 200 within 30 s, TLS valid for 7 more days, one retry per failed run. **Off unless `AVAILABILITY_TEST=true`.** | (the test itself; it alerts through the rule below) | |
| `alert-hoss-down-prod` (metric alert) | The test's results. **Off with the test.** | 2 of the 3 locations fail in the same 5-minute window. `/health/ready` reads the event store, so this covers the app being down, not starting, or not reaching the database. | 1 (error) |
| `alert-hoss-api-5xx-prod` (log alert) | `requests` whose URL has `/api/` and whose code is 5xx, counted with `itemCount` | More than **5** in 10 minutes, checked every 5 minutes. A database failover gives a few 503 `DatabaseUnavailable`; a broken deploy or a database that is gone gives many. | 2 (warning) |
| `alert-hoss-exceptions-prod` (log alert) | `exceptions` | More than **10** in 10 minutes, checked every 5 minutes. | 2 (warning) |

Every rule resolves itself when the condition clears, and Azure emails that too. The thresholds are `main.bicep`
parameters (`apiFailureThreshold`, `exceptionThreshold`, `availabilityFailedLocations`): raise one that fires on noise
rather than turning the rule off.

**The availability test is off for now (owner's decision, #278).** The test resource and its site-down alert are
deployed but disabled until the repository variable `AVAILABILITY_TEST` is `true` (unset, or anything else, is off).
Without it **there is no site-down alert**: an app that is down answers nothing, so it records no 5xx and no exceptions
either. The 5xx and exception alerts work regardless, for a site that is up but failing. **Turn it on
before App Store submission:**

```bash
gh variable set AVAILABILITY_TEST -R david-acm/hoss --body true
gh workflow run deploy.yml -R david-acm/hoss --ref main     # or wait for the next deploy: the variable is in the fingerprint
```

**What turning it on costs:** the test runs, billed per run per location: 3 locations x 12 runs an hour is about 26,000 runs a
month, roughly **$31 a month** at Azure Monitor's list price for standard tests (about $0.0012 a run when this was written: check
the [pricing page](https://azure.microsoft.com/pricing/details/monitor/)). The two log alerts are about $1.50 a month each, the
metric alert cents, the emails free. The app is [always on](#always-on) anyway; the test's requests cost it a little of its idle
time. So with the test on, prod runs at roughly **$70-85 a month**, well past the $30 budget (`monthlyBudgetAmount` in
`infra/env/prod.bicepparam`). With `MIN_REPLICAS=0` the test would also keep the app from ever scaling to zero: a request every
5 minutes is traffic.

- **Turn it off again:** delete the variable (or set it to anything but `true`); the next deploy disables the test and
  its alert, keeping the resources.
- **Run it less often:** `availabilityTestFrequencySeconds = 900` in `infra/env/prod.bicepparam` (15 minutes; the
  alert window follows) cuts the test runs to about $10 a month.
- **Fewer locations:** `availabilityTestLocations` in `main.bicep` (then lower `availabilityFailedLocations` to 1, and
  expect the odd false alarm from one location's network).

## How a deploy runs

A deploy is triggered by a push to `main` that touches `src/**` (except the iOS app, `src/Hoss.Shell/**`, which is not
in the image), `infra/**`, `Dockerfile`, the build props, the deploy workflows or their scripts (a docs-only, tests-only
or CI-only merge never rolls prod: [ci-scope.md](ci-scope.md)); by the **weekly full run** (Mondays 05:17 UTC); or by
a manual **Run workflow**. Prod never rolls a commit CI has not passed, and it skips the infrastructure
steps when they have nothing to do.

```
push to main
  validate, scripts       Bicep build + lint; the deploy scripts' tests (no credentials; also on PRs)
  plan                    infrastructure needed? (deploy-plan.sh)                          ~10 s
  infra   ─┐              Bicep + database user, or only "read what exists" when skipped   ~2.5 min / ~20 s
  image   ─┤ in parallel  az acr build of hoss-web:<sha>                                   ~2 min
  ci      ─┘              waits for CI's verdict on the same commit (wait-for-ci.sh)        as long as CI
  roll                    az containerapp update, /health/ready, API smoke test            ~1 min
  live-smoke              the browser smoke test against the live site                     ~1.7 min
  iac-scan                the Bicep security scan, report only (beside live-smoke)          ~2 min
  image-scan              Trivy scan of the released image (report only; deploy.yml)    a few min
```

1. **validate** and **scripts.** `az bicep build` (which runs the linter; the security rules in
   `infra/bicepconfig.json` are errors) and `build-params`; shellcheck and
   `tests/scripts/deploy-gate.test.sh` for the two scripts below. No credentials. Both also run on pull
   requests that touch `infra/**`, the `Dockerfile`, the deploy workflows or those scripts.
2. **The deploy** (`deploy-azure.yml`). Skipped unless `DEPLOY_ENABLED == 'true'`. The whole run holds
   `concurrency: hoss-deploy` and is never cancelled once started.
   - **plan** (`.github/scripts/deploy-plan.sh`) decides whether the infrastructure steps run. They are
     skipped only when all of this holds; otherwise (and whenever it can't tell) they run:
     - it is a push (or a manual run without `full`), not the weekly scheduled run;
     - an earlier prod run on `main` recorded the infrastructure it left (its infra job's artifact
       `infra-applied-prod-<fingerprint>`, kept 90 days), and that run's commit is an ancestor of this one;
     - nothing under `infra/`, `deploy.yml` or `deploy-azure.yml` changed between that commit and this one.
       The comparison is with that **last recorded deploy**, not with the previous commit, so a change
       whose own deploy failed early is still applied by the next one;
     - the inputs Bicep reads from outside git are the same: `AZURE_LOCATION`, `AZURE_RESOURCE_GROUP`,
       `AZURE_SUBSCRIPTION_ID`, `AZURE_CLIENT_ID`, `MIN_REPLICAS`, `DATABASE_SKU` and the secrets
       `BUDGET_ALERT_EMAIL` and `FEEDBACK_INBOX_KEY`. The artifact's name carries a 16-character hash of them (never
       a secret itself), so changing one makes the next deploy a full one.
   - **infra** (OIDC login with `AZURE_CLIENT_ID`) reads the image the app currently runs (so Bicep does not
     roll it back), the budget's start date (Azure will not let you change it), and the app and registry
     names. When the plan skips the infrastructure and all of those exist, that is all it does. Otherwise:
     1. only if the database is moving off the free offer, turns its free limit off
        ([above](#leaving-the-free-offer-prods-one-time-move-to-basic));
     2. `az deployment sub create` with `infra/main.bicep` and `infra/env/prod.bicepparam`. This is
        idempotent. On the **first** run the app does not exist and there is no image yet, so the
        container app is skipped and everything else is created;
     3. opens the SQL firewall to the runner's IP and runs `infra/sql/grant-app-identity.sql`
        with go-sqlcmd (`ActiveDirectoryDefault`, which uses the job's OIDC token). The identity becomes
        `db_datareader` + `db_datawriter` + `db_ddladmin` + `EXECUTE`, so the app can create its
        schema at startup (`ApplyAllDatabaseChangesOnStartup`). The step is idempotent and
        retries while a paused database resumes. The firewall rule is removed afterwards, even
        if the step fails.

     Last, on prod, it uploads the record the next plan reads.
   - **image**, at the same time: `az acr build` builds `hoss-web:<sha>` and `:latest` inside the
     registry, so there is no docker login and no Docker daemon on the runner. On the very first deploy
     there is no registry yet; the roll job builds the image once the infrastructure exists.
   - **ci** (prod only), at the same time (`.github/scripts/wait-for-ci.sh`): polls the push run of
     `ci.yml` on the commit being deployed (the `image_tag` commit on a rollback) every 20 s for up to
     20 minutes. CI's verdict is its final job **`CI result`**; until `ci.yml` has that job, every job of
     the run must end success or skipped. Red (or cancelled) CI fails the deploy with the failing jobs
     named; no CI result within 20 minutes fails it too. Either way nothing is rolled. **While it waits, a
     newer deploy run queued behind it takes over:** this run ends green without rolling ("superseded"),
     and the newer one rolls main's newest commit once its own CI is green. A red commit stays red.
   - **roll**, once infra, image and (prod) CI are all green:
     1. rolls the app to the new image: `az containerapp update --image` if the app already
        exists; on the first run, the same Bicep again with the image;
     2. waits for `/health/ready` (`infra/scripts/wait-ready.sh`): `GET https://<fqdn>/health/ready`
        must answer 200 within about 5-15 minutes (20 tries, 15 s apart). Ready means the app started
        (it applies its schema at startup) and can reach the event store through its managed identity;
     3. API smoke test (`infra/scripts/smoke-api.sh`): creates a game, four players join and ready
        up, the dealer deals, and every player sees stage Bidding with six cards; then the SignalR
        hub negotiates. Blocking: a failure fails the deploy (the new image is already live).
3. **Browser smoke test (live site)** (job `live-smoke`, once the app rolled):
   `SmokeShould` from `tests/Hoss.E2eTests` in headless Chromium against `https://<fqdn>`
   (`HOSS_BASE_URL`). It turns the run red but cannot stop or undo the deploy. Screenshots + TRX:
   artifact `live-smoke-<run id>`, 7 days.
4. **Bicep security scan** (job `iac-scan`, once the app rolled, beside `live-smoke`): the
   [scan below](#bicep-security-scan) on the commit this run deployed. Report only.
5. **Image vulnerability scan** (job `image-scan` in `deploy.yml`, once prod rolled; see [below](#image-scan)).

**Timing** (from the runs of 12-14 Dec 2026). Before the gate, the deploy job took about 4.3 minutes
(median; Bicep 1.2, image 2.0) and rolled whatever CI said. Now the image and the infrastructure are ready
before CI on the same commit usually finishes (CI's median on `main` 3.3 minutes, p90 7.3), so the app rolls
about a minute after CI turns green: about the same median time to live, later only when CI is slow, and
never a red commit. A push that leaves `infra/` alone also skips Bicep and the database user.

Every deploy leaves one smoke game from the API smoke test (players `smoke-<run id>-1..4`) and one from the
browser smoke test (Alice, Bob, Carol, Dave) in the production database.

**When a deploy did not roll:**
- *CI is not green on <sha>:* fix main; the next push deploys. If CI only flaked, re-run CI, then
  **Re-run failed jobs** on the deploy run: the wait sees the green result and the roll proceeds.
- *superseded:* nothing to do; the newer run deploys.
- *Changed a deploy variable or the inbox key:* the next deploy runs the infrastructure on its own (the
  fingerprint changed). To apply it at once: Actions → CD - Deploy → Run workflow (`full` is not needed).

**Manual runs:** Actions → CD - Deploy → Run workflow on `main`. `full` also runs the infrastructure
steps when nothing changed. `skip_ci_wait` rolls without waiting for CI: emergencies only.

**Rolling back:** Run workflow → `image_tag = <older sha>` (the full 40-character SHA of a `main` commit).
This skips the build and rolls to that tag, once CI on that commit is confirmed green (it was, if it ever
deployed); `skip_ci_wait` skips that check.

## Bicep security scan

**PSRule for Azure** (Microsoft's rules for the Well-Architected Framework, baseline `Azure.Pillar.Security`) reads
`infra/env/prod.bicepparam` and `dev.bicepparam`, expands each with `infra/main.bicep` and `modules/workload.bicep` the
way a deploy would, and checks the resources: public network access, minimum TLS, Entra-only auth, local auth,
auditing and diagnostic logs, Defender, managed identity, secrets in deployment history. It complements **validate**
(the Bicep linter checks the code; this checks the configured resources).

- **Workflow:** `.github/workflows/iac-scan.yml`, the action `microsoft/ps-rule` pinned to a commit (v2.9.0) with the
  `PSRule.Rules.Azure` module from the PowerShell Gallery (newest release, `>=1.47.0` per `ps-rule.yaml`, so new rules
  show up as they ship, like CodeQL's queries).
- **When:** once per prod release (`deploy.yml`'s `iac-scan` job, after the roll, on the deployed commit; a
  rollback or the weekly full run is a release too), by hand (Actions → Bicep security scan → Run workflow), and on a
  PR that changes the scan's own files. Not on every infra PR.
- **Report only**, like `security.yml`: never a required check, never in the roll's `needs`, and a finding never turns
  the job red (PSRule's step is `continue-on-error`; its "assertions failed" annotation is expected). Read the job
  summary: one row per finding (rule, resource, level, fix) and the suppressions. The same findings go to the
  Security tab under the code-scanning category `iac`; the SARIF is kept as the artifact `iac-scan-<run id>`, 30 days.
  The parameter files read placeholders for the image, budget email and inbox key, so the app, budget and inbox
  secret are in the expansion; nothing calls Azure.
- **Suppressions:** a rule that clashes with a deliberate decision is suppressed in `.ps-rule/Hoss.Rule.yaml`, one
  suppression group per decision, its `# Synopsis:` line the reason (shown in the summary): the public game site
  (external ingress), no private networking (Container Apps environment public access, SQL "allow Azure services"),
  the Basic registry (no network rules or export policy without Premium). Reliability and cost rules are not in the
  baseline, so the one replica (ADR 0006), scale to zero and the database SKUs need no suppression. A real finding is
  either fixed in the Bicep (an infra change: the owner decides) or, once decided against, suppressed there with
  the reason. Never suppress a finding nobody has weighed.

## Image scan

Every production release (a push that rolled prod, a manual run, a rollback, the weekly full run) ends with a
**container image vulnerability scan**: `deploy.yml`'s `image-scan` job, once the deploy (roll and smoke tests) has finished.
Like `security.yml` it is **a report, not a gate**: it is not in the roll's `needs`, it is `continue-on-error`, and
Trivy runs with `exit-code: 0`, so neither a finding nor a failed scan holds up, fails or undoes a deploy (new
advisories are published after the code was written). It does not run for dev deploys or pull requests.

- **What is scanned.** The job builds the repo's `Dockerfile` at the commit that was rolled (the `image_tag` commit on
  a rollback) on the runner and scans that, rather than pulling `hoss-web:<sha>` from the registry: no Azure login or
  registry token in a job that does not need one. The base images are pinned by tag (`sdk:10.0.405`,
  `aspnet:10.0.16`), so it is the rolled image's content unless MCR re-published the tag in between (a rebuilt tag
  only ever carries newer OS packages).
- **How.** [Trivy](https://trivy.dev) through `aquasecurity/trivy-action` (pinned to a commit SHA; Dependabot bumps
  it), Trivy itself pinned by the action's `version` input, OS packages and .NET libraries (`--scanners vuln`).
- **Where the findings go.** The job summary: a table of severity, package, installed → fixed version, advisory and
  where it was found, CRITICAL first, with a `::warning::` annotation when there are any
  (`.github/scripts/image-scan-summary.sh`, tested by `tests/scripts/image-scan.test.sh` in Build & test, which also
  checks that the job stays report only). The same findings as SARIF in **Security → Code scanning**, category
  `container-image`; an alert closes by itself once a later release's scan no longer finds it.
- **Settings** (repository variables, both optional): `IMAGE_SCAN_SEVERITY` (default `HIGH,CRITICAL`; e.g.
  `MEDIUM,HIGH,CRITICAL`) and `IMAGE_SCAN_IGNORE_UNFIXED` (`true` leaves out findings with no fix released yet;
  default: they are listed as "no fix yet").
- **Acting on a finding.** An OS package (Ubuntu, in the `aspnet` base image) is fixed by a newer base image tag:
  Dependabot's weekly docker PR, or bump the `aspnet` tag in the `Dockerfile` by hand. A .NET library is fixed by a NuGet
  bump or a pin in `Directory.Packages.props` (the `Vulnerable NuGet packages` job in `security.yml` reports those too).
- **Locally.** `docker build -t hoss-web:scan .` then `trivy image --scanners vuln --severity HIGH,CRITICAL
  hoss-web:scan` (or `--format json -o trivy.json` and `bash .github/scripts/image-scan-summary.sh trivy.json`).

## Custom domain

Prod answers on **https://playhoss.app** as well as its `*.azurecontainerapps.io` address. The iOS app uses
`https://playhoss.app` by default for its API, hub and links opened in Safari; `HossApiAddress` can still be overridden
to build against another site. The domain is registered at Porkbun (owner's account); its DNS is Porkbun's.

The app's Universal Links association is served at
[`https://playhoss.app/.well-known/apple-app-site-association`](https://playhoss.app/.well-known/apple-app-site-association)
and matches game links under `/games/`.

DNS records at Porkbun (set once, by hand):

| Type | Host | Value |
|---|---|---|
| A | `@` | the Container Apps environment's static IP (`az containerapp env show -g rg-hoss-prod -n cae-hoss-prod --query properties.staticIp`) |
| TXT | `asuid` | the environment's custom domain verification ID (`--query properties.customDomainConfiguration.customDomainVerificationId`; not a secret) |

How the deploy keeps it (`infra/env/prod.bicepparam` sets `customDomainName`; dev has none):

1. **Read current state** looks up the environment's issued managed certificate for the domain
   (`infra/scripts/custom-domain.sh certificate`) and passes its id to the Bicep as `CUSTOM_DOMAIN_CERTIFICATE_ID`.
2. The Bicep declares the domain on the app's ingress: bound to that certificate (`SniEnabled`), or, when there is
   none yet, added unbound (`Disabled`). Declaring it is what stops a Bicep deploy from removing it.
3. **Bind the custom domain's certificate** (`custom-domain.sh bind`): if the domain is not bound, asks Azure for a free
   managed certificate (HTTP validation, which an apex domain needs; a few minutes) and binds it. The next deploy's
   Bicep finds the certificate and keeps the binding. Azure renews managed certificates on its own.

If the bind step fails, check the two DNS records (`dig +short A playhoss.app`, `dig +short TXT asuid.playhoss.app`)
and run the deploy again with `full: true`. Tested by `tests/scripts/custom-domain.test.sh`.

## The dev environment

A second, separate copy of Hoss for trying a branch on Azure before it merges. It is deployed **only by
hand**, from any branch, and holds whatever was deployed last. Pull requests never deploy to it, and
production is not touched by it.

**Deploy a branch to dev:** Actions → **Deploy to dev** → **Run workflow** → *Use workflow from* = your
branch → **Run workflow**. Or from the terminal:

```bash
gh workflow run deploy-dev.yml -R david-acm/hoss --ref <branch>
gh run watch -R david-acm/hoss "$(gh run list -R david-acm/hoss --workflow deploy-dev.yml -L 1 --json databaseId -q '.[0].databaseId')"
```

GitHub runs the workflow file from the branch you pick, so the branch must contain
`.github/workflows/deploy-dev.yml` (anything branched from, or merged with, a `main` that has it). It
runs the same job as production (`deploy-azure.yml`): Bicep, database user, `az acr build` of the
branch's SHA into **dev's own registry**, roll, `/health/ready`, the API smoke test and the browser
smoke test, all against the dev URL. It is skipped while `DEPLOY_ENABLED` is not `true`.

**Finding the URL:** the run's Summary page shows `Hoss deployed to dev: https://...` with the branch and
SHA it deployed. It looks like `https://ca-hoss-web-dev.<random-name>.<region>.azurecontainerapps.io`
and stays the same until `rg-hoss-dev` is deleted. From the CLI:
`az containerapp show -g rg-hoss-dev -n ca-hoss-web-dev --query properties.configuration.ingress.fqdn -o tsv`.

**What it is:** `infra/env/dev.bicepparam` with the same template: the same subscription
(`AZURE_SUBSCRIPTION_ID`) and region (`AZURE_LOCATION`), resource group `rg-hoss-dev`, and its own
`id-hoss-dev`, `log-hoss-dev`, `appi-hoss-dev`, `crhossdev<suffix>`, `sql-hoss-dev-<suffix>` with
`sqldb-hoss`, `cae-hoss-dev`, `ca-hoss-web-dev` and budget `hoss-budget-dev` ($10, only with
`BUDGET_ALERT_EMAIL`). Every name carries `dev`, and the registry and SQL server suffix comes from the
resource group, so nothing collides with prod. Its sizing is fixed in the parameter file (`MIN_REPLICAS`
and `DATABASE_SKU` size prod only): 0..1 replicas and a `FreeServerless` database.

**Free database:** a subscription can hold up to **10** free-offer databases, each with its own monthly
allowance ([free tier](https://learn.microsoft.com/azure/azure-sql/database/free-tier),
[FAQ](https://learn.microsoft.com/azure/azure-sql/database/free-tier-faq)), so dev's is free too and
never eats into prod's 100,000 vCore-seconds. A deleted free database frees its slot within about an hour.

**How it logs in:** the dev job runs in the GitHub environment `dev`, so its OIDC token's subject is
`repo:david-acm/hoss:environment:dev` whatever the branch. One federated credential (`hoss-dev`) on the
same deploy app registration covers it; prod's job runs in no environment and keeps
`repo:david-acm/hoss:ref:refs/heads/main`. Anyone who can run workflows can deploy any branch to dev,
with the same Azure rights as prod's deploy; to limit that, add deployment branch rules or required
reviewers to the `dev` environment (Settings → Environments → dev).

**No CI wait, always full:** a dev deploy rolls as soon as its image is built (the branch may have no CI run)
and always runs Bicep and the database user (dev holds whatever branch was deployed last).

**Separate queues:** prod deploys use `concurrency: hoss-deploy`, dev deploys `hoss-deploy-dev`. A dev
deploy never waits for, blocks or cancels a prod deploy. Two dev deploys queue; the later one wins.

**Cost:** about **$5 a month** on top of prod, almost all of it dev's Basic registry; the app scales to
zero and the database is free (paused once its allowance runs out, until the 1st).

**Data:** dev has its own database, so games on dev never reach prod. Every dev deploy leaves its smoke
games there.

**Tear it down:** `az group delete -n rg-hoss-dev --yes` removes everything dev has (database
included); nothing of prod's is in it. The next Deploy to dev recreates it, with a new URL. To retire
dev completely, also delete the `hoss-dev` federated credential
(`az ad app federated-credential delete --id <AZURE_CLIENT_ID> --federated-credential-id hoss-dev`) and
the `dev` environment (Settings → Environments).

## Staging and load tests

A third copy, **created for one load run and deleted when it ends**: `rg-hoss-staging`, from
`infra/env/staging.bicepparam` (prod's shape: S0 database, one 0.5 vCPU / 1 GiB replica; or a bigger candidate
size), started only by hand with **Load test (staging)** (`gh workflow run load-test.yml -f scenario=S1 ...`). It has
its own registry, its own Log Analytics workspace and Application Insights with a 2 GB daily cap, reads no shared
feature-flag store, and never touches prod's group, address or logs. What a run does, its inputs, the artifact, cost
per run (about $0.25-1.50), the safety guarantees and the owner's one-time setup (`owner-setup.sh --staging`):
**[docs/staging.md](staging.md)**.

## The feedback inbox

`/feedback-inbox` lists what players sent with the feedback button, newest first (50 a page, filter by
category). There is no login: it opens with a long key, and nothing links to it.

- **Turn it on:** `infra/scripts/owner-setup.sh --inbox-key` (needs only `gh` and `openssl`). It
  generates a 64-character key, stores it as the repository secret `FEEDBACK_INBOX_KEY` without
  printing it, and keeps your copy in `~/.hoss-feedback-inbox-key` (mode 600; `--key-file` to put it
  elsewhere). The next deploy (`gh workflow run deploy.yml -R david-acm/hoss --ref main`, or any push
  to `main`) passes it to Bicep as a `@secure()` parameter, which makes it the Container Apps secret
  `feedback-inbox-key` and the app setting `Feedback__InboxKey`. Deploy to dev uses the same key.
- **Open it:** `https://<fqdn>/feedback-inbox#key=<the key from ~/.hoss-feedback-inbox-key>`. The key
  is in the URL *fragment*, which the browser never sends to the server, so it reaches no request log.
  The page keeps it for that tab (sessionStorage) and removes it from the address bar at once; the API
  call sends it in the `X-Hoss-Inbox-Key` header.
- **Off:** with no secret (or a key under 32 characters) the inbox is off: the page and
  `GET /api/feedback` answer 404. A wrong key gets a 404 too, and the page then shows "Nothing here."
- **Rotate:** run `--inbox-key` again (it asks before replacing the key), then deploy. **Turn it off:**
  `gh secret delete FEEDBACK_INBOX_KEY -R david-acm/hoss`, then deploy.
- **Earlier notes:** the inbox reads a `FeedbackNote` document written with each submission, so notes
  sent before the inbox was deployed are not listed; they are still in the event store
  (`feedback-*` streams, event type `feedback_submitted`).

## Owner setup

The one-time GitHub, Entra and Azure steps are in [azure-setup-walkthrough.md](azure-setup-walkthrough.md)
(dev: step 7, or `infra/scripts/owner-setup.sh --dev`).

## What the app has to provide

These are requirements on `src/Hoss.Web`; the infrastructure assumes them.

- It reads `ConnectionStrings:Hoss`. The app setting is `ConnectionStrings__Hoss`.
- **`Microsoft.Data.SqlClient.Extensions.Azure`** must be referenced (same version as
  Microsoft.Data.SqlClient, 7.1.x). SqlClient 7 moved Entra authentication out of the core
  package, and without it `Authentication=Active Directory Managed Identity` fails at runtime.
- It listens on 8080. The image sets `ASPNETCORE_HTTP_PORTS=8080`.
- Pre-generated Wolverine code is committed (Production is `TypeLoadMode.Static`), and the
  schema is applied at startup.
- Tolerating a paused database (#96; dev's free serverless database, and prod's on a rollback to
  serverless; prod's S0 database never pauses, so there the retries only cover a failover): a paused serverless database answers the first connection
  with error 40613 **at once** while it resumes (usually under a minute), so `Connect Timeout=90`
  alone does not ride it out; SqlClient's own open retries do, and by default an Azure SQL
  endpoint gets only 2 of them, 10 s apart (about 20 s). The app therefore adds
  `ConnectRetryCount=6;ConnectRetryInterval=10` to the connection string unless it names its own
  (`src/Hoss/ServerlessResume.cs`): about a minute of retries, inside the 90 s timeout. If startup
  still fails, Container Apps restarts the container, and the startup probe allows 3 minutes.
- What players see while the database is away (`tests/Hoss.WebTests/Chaos/DatabaseFaultsShould`): a
  call the database fails answers **503** `DatabaseUnavailable` (with `Retry-After: 5`), nothing of
  it was written or pushed, and the page says "The game server is busy. Try again in a moment.";
  a call made while the database hangs (under the 30 s command timeout) waits and goes through once it
  answers. Bots carry
  on once it is back.
- Cold start on prod: the app only (about 20 s); the S0 database is already online.
  Cold start on dev (the app at zero, the database paused): requests wait while the replica starts; the
  replica starts once the database answers (the schema is applied first), so the first player's wait
  is the container start plus the resume. In process, with the database paused 20 s, the host was
  up 20.3 s after the first request and four players were seated and ready 0.5 s later. Not yet
  measured on the dev site (#96, experiment 6).
- Health (`src/Hoss.Web/Health.cs`, anonymous): `/health/live` checks nothing (the startup and
  liveness probes), `/health/ready` reads the event store (the readiness probe and the deploy's gate)
  and answers 503 within its 8 s check timeout when the database does not answer, then 200 as soon
  as it does, without a restart.
  A database waking up only takes the replica out of rotation; liveness never restarts it for that.
- Every deploy replaces the single revision, so open tables lose their Blazor circuit. The page shows
  a themed RECONNECTING banner, then reloads itself onto the new server, and the table URL (or the
  landing page's RESUME) puts each player back in their seat. Deploying mid-game
  costs players a few seconds, not their game.

## Day-two operations

Something is wrong in production: start at [`runbook.md`](runbook.md).

```bash
RG=rg-hoss-prod
az containerapp logs show -g $RG -n ca-hoss-web-prod --type console --follow   # app logs
az containerapp revision list -g $RG -n ca-hoss-web-prod -o table
az sql db show -g $RG -s <sql-server> -n sqldb-hoss --query "{status:status, sku:currentSku.name, free:useFreeLimit}"
az sql db list-usages -g $RG -s <sql-server> -n sqldb-hoss -o table             # used space (S0: 250 GB)
az group delete -n $RG                                                          # remove Hoss entirely
```

Removing a player's name or a feedback note on request (the privacy page's promise): the `redact-player` and
`remove-feedback` commands, run in the container. Runbook: [data-requests.md](data-requests.md).

To query the database yourself: the Entra admin is the deploying service principal, so a
human has no login by default. To give one, add a line to `infra/sql/grant-app-identity.sql`
that creates your user the same way (`CREATE USER [you@domain] WITH SID = <your object id as
binary>, TYPE = E`), then add your IP with `az sql server firewall-rule create`. The other
option is to make an Entra group the admin, with the deploying identity as a member; this is
one of the open questions in the PR.
