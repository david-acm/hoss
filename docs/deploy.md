# Deploying Hoss to Azure

Hoss runs as one container app on Azure Container Apps, with Azure SQL as its only store
(Polecat events and documents, plus the Wolverine outbox). Everything lives in one resource
group. `.github/workflows/deploy.yml` (**CD - Deploy**) deploys production; its steps live in
`.github/workflows/deploy-azure.yml`, which **Deploy to dev** (`deploy-dev.yml`) reuses to put any
branch on a separate [dev site](#the-dev-environment).

The setup follows farkle's (same OIDC app registration, its own subscription, Container Apps,
Bicep, `DEPLOY_ENABLED` gate), but it is smaller. Hoss has no persistent/disposable split,
no Key Vault, no passwords, no AVM modules, no approval gate, and one deploy job instead of four
workflows.

## What gets deployed

| Resource | Name (prod) | Notes |
|---|---|---|
| Resource group | `rg-hoss-prod` | Holds everything. Deleting it removes Hoss completely. |
| User-assigned identity | `id-hoss-prod` | The app's only credential: it pulls the image (AcrPull) and logs in to SQL. |
| Log Analytics | `log-hoss-prod` | Container logs and Application Insights data. Retention is 30 days, with a 0.5 GB/day cap. |
| Application Insights | `appi-hoss-prod` | Workspace-based, on `log-hoss-prod`. The app gets its connection string as the secret env var `APPLICATIONINSIGHTS_CONNECTION_STRING`; see [`telemetry.md`](telemetry.md). |
| Container registry | `crhossprod<suffix>` | Basic SKU, admin user off. Images are built in it by `az acr build`. |
| SQL logical server | `sql-hoss-prod-<suffix>` | **Entra-only auth.** The deploying identity is the Entra admin. Firewall: "allow Azure services". |
| SQL database | `sqldb-hoss` | Default `FreeServerless`; see [Database SKU](#database-sku-and-replicas). |
| Container Apps environment | `cae-hoss-prod` | Consumption plan. |
| Container app | `ca-hoss-web-prod` | External ingress on 8080 (WebSockets/SignalR work). Sticky sessions. 0..1 replicas. |
| Budget | `hoss-budget-prod` | Emails at 80% and 100% of $20/month. Only created if `BUDGET_ALERT_EMAIL` is set. |

The files involved:
- `infra/main.bicep` is the subscription-scope template. It creates the resource group and calls the module.
- `infra/modules/workload.bicep` holds the resources.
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

These are set with repository variables `DATABASE_SKU` and `MIN_REPLICAS`.

| Setting | Monthly cost (approx.) | Behaviour |
|---|---|---|
| **`FreeServerless` + `MIN_REPLICAS=0`** (default) | ~$5 (the registry) | The app scales to zero when idle. Once the app is gone, the database pauses after 15 idle minutes. The free offer gives 100,000 vCore-seconds a month (about 55 hours online at 0.5 vCore). When those run out, the database **pauses until next month**: no bill, but no game. The first request after idle pays for a cold start (container start plus up to ~1 min of database resume). |
| `Serverless` + `MIN_REPLICAS=0` | ~$5 + usage | The same, billed per vCore-second with no monthly cap. |
| `Basic` + `MIN_REPLICAS=1` | ~$5 + ~$5 + app (~$10-15) | Always warm. Use this once people actually play. |

Do **not** pair a serverless database with `MIN_REPLICAS=1`. Wolverine's durability agent
polls the database, so a running app keeps it online all month. On `FreeServerless` that uses
up the free allowance in about two days. On `Serverless` it costs roughly $190/month.

`maxReplicas` is fixed at 1 because SignalR has no backplane.

The free offer only applies to a database when it is first created. Switching an existing
database between SKUs works, but you cannot move one back onto the free offer.

## How a deploy runs

A deploy is triggered by a push to `main` that touches `src/**`, `infra/**`, `Dockerfile`, the
build props or the workflow, or by a manual **Run workflow**.

1. **validate.** `az bicep build` (which runs the linter; the security rules in
   `infra/bicepconfig.json` are errors) and `build-params`. This needs no credentials. It also
   runs on pull requests that touch `infra/**`, the `Dockerfile` or the workflow.
2. **deploy.** Skipped unless `DEPLOY_ENABLED == 'true'`. It is serialised by
   `concurrency: hoss-deploy` and is never cancelled once started.
   1. OIDC login with `AZURE_CLIENT_ID`.
   2. Reads the image the app currently runs, so step 3 does not roll it back, and the
      budget's start date, which Azure will not let you change.
   3. `az deployment sub create` with `infra/main.bicep` and `infra/env/prod.bicepparam`. This is
      idempotent. On the **first** run the app does not exist and there is no image yet, so the
      container app is skipped and everything else is created.
   4. Opens the SQL firewall to the runner's IP and runs `infra/sql/grant-app-identity.sql`
      with go-sqlcmd (`ActiveDirectoryDefault`, which uses the az login). The identity becomes
      `db_datareader` + `db_datawriter` + `db_ddladmin` + `EXECUTE`, so the app can create its
      schema at startup (`ApplyAllDatabaseChangesOnStartup`). The step is idempotent and
      retries while a paused database resumes. The firewall rule is removed afterwards, even
      if the step fails.
   5. `az acr build` builds `hoss-web:<sha>` and `:latest` inside the registry, so there is no
      docker login and no Docker daemon on the runner.
   6. Rolls the app to the new image: `az containerapp update --image` if the app already
      exists; on the first run, the same Bicep again with the image.
   7. Wait for `/health/ready` (`infra/scripts/wait-ready.sh`): `GET https://<fqdn>/health/ready`
      must answer 200 within about 5-15 minutes (20 tries, 15 s apart). Ready means the app started
      (it applies its schema at startup) and can reach the event store through its managed identity.
   8. API smoke test (`infra/scripts/smoke-api.sh`): creates a game, four players join and ready
      up, the dealer deals, and every player sees stage Bidding with six cards; then the SignalR
      hub negotiates. Blocking: a failure fails the deploy job (the new image is already live).
3. **Browser smoke test (live site)** (job `live-smoke`, after `deploy` once it rolled the app):
   `SmokeShould` from `tests/Hoss.E2eTests` in headless Chromium against `https://<fqdn>`
   (`HOSS_BASE_URL`). It turns the run red but cannot stop or undo the deploy. Screenshots + TRX:
   artifact `live-smoke-<run id>`, 7 days.

Every deploy leaves one smoke game from step 8 (players `smoke-<run id>-1..4`) and one from the
browser smoke test (Alice, Bob, Carol, Dave) in the production database.

**Rolling back:** Actions → CD - Deploy → Run workflow → `image_tag = <older sha>`.
This skips the build and rolls to that tag.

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
- Tolerating a paused database (#96): a paused serverless database answers the first connection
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
- Cold start (the app at zero, the database paused): requests wait while the replica starts; the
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
  landing page's BACK TO YOUR GAME card) puts each player back in their seat. Deploying mid-game
  costs players a few seconds, not their game.

## Day-two operations

```bash
RG=rg-hoss-prod
az containerapp logs show -g $RG -n ca-hoss-web-prod --type console --follow   # app logs
az containerapp revision list -g $RG -n ca-hoss-web-prod -o table
az sql db show -g $RG -s <sql-server> -n sqldb-hoss --query status            # Online / Paused
az group delete -n $RG                                                          # remove Hoss entirely
```

To query the database yourself: the Entra admin is the deploying service principal, so a
human has no login by default. To give one, add a line to `infra/sql/grant-app-identity.sql`
that creates your user the same way (`CREATE USER [you@domain] WITH SID = <your object id as
binary>, TYPE = E`), then add your IP with `az sql server firewall-rule create`. The other
option is to make an Entra group the admin, with the deploying identity as a member; this is
one of the open questions in the PR.
