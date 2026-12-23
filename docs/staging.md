# Staging and load tests

Issue #99. Load and stress tests never run against prod: the app is public, and nothing can clean load games out of
prod's database. Each run goes to **staging** instead. Staging is a copy of prod's shape that
`.github/workflows/load-test.yml` creates for one run and **deletes when the run ends**. Nothing about prod or dev
changes because staging exists.

## What a run does

| Job | What it does |
|---|---|
| **Guard** | Checks the inputs and the target. The target group is `rg-hoss-staging` and nothing else: prod's group (`AZURE_RESOURCE_GROUP` or `rg-hoss-prod`), `rg-hoss-dev` and `rg-hoss-shared` are refused by name. It also checks that `DEPLOY_ENABLED` is on and that the commit has `tools/Hoss.Load` and `infra/env/staging.bicepparam`. Nothing is created until this job passes. |
| **Staging** | Runs prod's own deploy steps (`deploy-azure.yml`) with `target: staging`. It creates `rg-hoss-staging` from `infra/env/staging.bicepparam` at the size you asked for, builds the commit's image in staging's **own** registry, creates the database user, waits for `/health/ready` (`infra/scripts/wait-ready.sh`) and runs the API smoke test. The browser smoke test is skipped, and the owner's inbox key is not passed. |
| **Load** | Checks the app address again: it must be `ca-hoss-web-staging.<env>.<region>.azurecontainerapps.io`, and not playhoss.app or the address Azure reports for prod's app. Then it builds the runner and runs `tools/Hoss.Load` against that address. Afterwards it reads the platform metrics for the run's window and the saved telemetry queries. The report goes into the artifact and the job summary. The job times out after 100 min, so a hung run can't keep the bill going. |
| **Wait for the last staging to go** | Before the deploy. A run queued behind another starts as soon as that run's delete step ends, but Azure can take longer than its 10 minutes to delete the group, and deploying into a group being deleted fails (`ResourceGroupBeingDeleted`). This step waits up to 30 min for that group to go; with no group, or one kept by a run with `keep`, it goes on at once. |
| **Post the run on #99** | **Always runs** once the guard let the run through (#412), after the delete. It posts one comment on [#99](https://github.com/david-acm/hoss/issues/99): the ref and commit measured, any switch the runner printed (such as `push payload: ...`), the inputs and size, how the deploy and load jobs ended, the stop reason, games and tables, errors, p50/p95 of card play, bids, the game re-read, push to re-read and bot lateness, peak database and app load (or which of them could not be read), and whether staging was kept. The same text goes into the job summary. It is the only job with `issues: write`; a refused comment is a warning, not a red run. See [The run's comment and the wiki summary](#the-runs-comment-and-the-wiki-summary). |
| **Delete staging** | **Always runs**, after a failure, a cancel or a timeout too, unless `keep` is on. It repeats the group guard and refuses a group that holds any container app other than `ca-hoss-web-staging`. It permanently deletes the Log Analytics workspace (so the next run starts empty) and runs `az group delete`, then waits up to 10 min. It passes once the group is gone or still `Deleting`. If the group is still there in any other state, it fails and prints the delete command. |

One run at a time (`concurrency: load-test`). A second run queues, so it never deploys over a run in progress or
races its teardown. The steps' logic is in `.github/scripts/load-test.sh`, tested without Azure by
`tests/scripts/load-test.test.sh` (CI's Build & test).

## Starting a run

```bash
gh workflow run load-test.yml -R david-acm/hoss -f scenario=S1 -f tables=10 -f duration=00:10:00
gh workflow run load-test.yml -R david-acm/hoss -f scenario=S2 -f tables=5 -f ramp_per_minute=10 -f duration=00:30:00
gh workflow run load-test.yml -R david-acm/hoss -f scenario=S6 -f tables=5 -f ramp_per_minute=10 -f duration=00:20:00 -f size=s1
```

| Input | Default | Meaning |
|---|---|---|
| `ref` | `main` | The branch, tag or commit to deploy and measure. The workflow resolves it to a commit once, and every job uses that commit. |
| `scenario` | `S1` | `S1` steady, `S2` ramp to break, `S6` bot-heavy (#99; the runner's README). |
| `tables` | `10` | 1 to 1000. Tables at the start: S1 keeps that many going; S2 and S6 start there and add `ramp_per_minute` each minute, so a 30-minute ramp of 10 a minute from 5 reaches about 295. |
| `duration` | `00:10:00` | `hh:mm:ss`, at most an hour. |
| `size` | `prod-shape` | See below. |
| `ramp_per_minute`, `bot_share` | empty | Passed to the runner only when set. |
| `keep` | `false` | Debugging only. When on, staging is **not** deleted, and the run ends with a warning and the delete command. |

Sizes (`infra/env/staging.bicepparam`). Each is one parameter-file entry, so a new candidate is a one-line change:

| `size` | Database | App |
|---|---|---|
| `prod-shape` | Standard S0, 10 DTU (prod's; Basic, 5 DTU, before prod moved to S0) | 0.5 vCPU / 1 GiB |
| `s0`, `s1`, `s2` | Standard S0 / S1 / S2: 10 / 20 / 50 DTU | 0.5 vCPU / 1 GiB |
| `bigger-cpu` | Basic | 1 vCPU / 2 GiB |
| `s1-bigger-cpu` | S1 | 1 vCPU / 2 GiB |

Every size has one replica. `maxReplicas` stays 1 because SignalR has no backplane (ADR 0006).

## Reading the results

The run's comment on #99 (above) has the numbers most runs need. The run's summary page shows tables built from the runner's `summary.json` and the peak and average of each platform
metric. The artifact `load-test-<run id>-<attempt>` (kept 30 days) holds:

- the runner's output: the NBomber reports, `summary.json`, and `games.txt` (the game ids it created);
- `metrics/`: one `az monitor metrics list` JSON per metric, per minute, over the run's window (`window.json` has the start and end):
  - SQL: `dtu_consumption_percent`, `cpu_percent`, `workers_percent`, `sessions_percent`, `log_write_percent`, `physical_data_read_percent`, `connection_failed`, `deadlock`;
    each is asked with its namespace, and again up to 3 times when Azure refuses it (on load run 51072619090's S2
    database it refused valid metrics with a short list of "valid metrics", and answered within 1-3 tries); `database.json`
    keeps the database's tier, shown at the top of the summary's metrics table, and `sqldefinitions.json` the metrics Azure
    lists for it (a record only: that list can be short too);
  - the app: `UsageNanoCores`, `WorkingSetBytes`, `RestartCount`, `Requests`, `Replicas`;
- `queries/`: the saved queries `slow-requests`, `request-failures`, `rejections` and `turn-duration` (docs/telemetry/), run against staging's Application Insights over the window. Each is saved after a 3-minute wait for ingestion, because the workspace is deleted with the group.

Application Insights samples traces (docs/telemetry.md), so the runner's client-side percentiles are the primary
numbers. The saved queries are a second view.

## The run's comment and the wiki summary

Every run leaves two records, so anyone, an agent included, can quote it without the job summary, the artifact or Azure:

- **The raw run, automatically:** one comment on [#99](https://github.com/david-acm/hoss/issues/99) per run, written by
  `load-test.sh comment` and posted by `load-test.sh post` (tested by `tests/scripts/load-test.test.sh`, fake `gh`). A run
  that failed or stopped early still gets one: it names the commit and says what failed.
- **The summary, kept current by hand:** the wiki page
  [Load test summary](https://github.com/david-acm/hoss/wiki/Load-test-summary) holds one table per question (tables
  held per database tier and app size, and cost per game) plus a log with one row per run.

### The wiki summary

The workflow can't update the wiki itself: a workflow's `GITHUB_TOKEN` has no access to a repository's wiki, and
pushing there would need a personal access token stored as a secret, which this repo doesn't hold. So after a run:

1. Open the run's comment on #99 and expand **Row for the wiki's load-test summary**.
2. On the wiki page, choose **Edit** and paste that row at the top of the **Runs** table.
3. If the run changes a conclusion (a tier's table limit, the cost per game, the bottleneck), update the table above it
   in the same edit and say which run it came from.

The row's columns: date, run, ref and commit, switches, scenario, size, tables (start and ramp), duration, `full` or
`early`, peak DTU, card play p50 / p95, bot lateness p50 / p95, errors of calls. "Saturates at" in the tier table is
read from the run's per-minute DTU against its ramp, so it stays a hand-written judgment.

## What staging is

`infra/env/staging.bicepparam`, with the same template as prod and dev, in the same subscription and region:

- **Group and names.** Resource group `rg-hoss-staging`. Every resource name carries `staging`: `ca-hoss-web-staging`, `sql-hoss-staging-<suffix>`, `crhossstaging<suffix>`, `log-hoss-staging`, `appi-hoss-staging`. Nothing collides with prod or dev.
- **Its own registry.** Prod's registry isn't used: pulling from it would mean a role assignment on a prod resource on every run, and the images would pile up there. A Basic registry is billed by the day, so a run costs about one day of it (~$0.17).
- **Its own telemetry.** Staging has its own Log Analytics workspace and Application Insights, with a **2 GB daily cap** (prod and dev: 0.5 GB). A run with unsampled logs stays well inside 2 GB. If a run does go past it, only that run's own telemetry stops. Prod's cap and alerts are never touched. At ~$2.30-2.80/GB, the cap also bounds a run's ingestion at about $5.
- **One warm replica.** `minReplicas 1` instead of prod's 0, so a quiet minute between the readiness check and the load, or within a ramp, never adds a cold start to the numbers. It is the same replica, so nothing else changes, and the group only lives for the run.
- **No feature-flag store.** `useSharedAppConfig = false`: staging takes no role and no audit route in the shared store in `rg-hoss-shared`. If it did, a deleted run would leave a dangling assignment there every time. The app falls back to the flags' defaults (shipped features on, new ones off, docs/feature-flags.md). `appSettings` pins the flags a run needs: `FeatureManagement__RateLimits=false`, so the rate limits (on by default, enforced in prod: ADR 0012) log but never refuse the load. If prod has turned on a flag that changes server work (e.g. `HardBot`), add it there too.
- **What it leaves out.** No custom domain, no alerts, no availability test, no feedback inbox key, and no budget inside the group (see the cost section).

Prod and dev deploy exactly what they deployed before staging existed. The new parameters (`databaseSku` S0/S1/S2,
`webCpu`, `logDailyQuotaGb`, `useSharedAppConfig`, `appSettings`) default to today's values (Basic or FreeServerless,
0.5 vCPU / 1 GiB, 0.5 GB, the shared store, no extra settings). `bicep build-params` gives byte-identical parameters
for `prod.bicepparam` and `dev.bicepparam` before and after this change.

## Cost of a run

Rough figures, eastus2 list prices. For a typical ~1 h of staging life (about 20 min deploy, the run, about 10 min capture and delete):

| Item | Cost |
|---|---|
| App, 0.5 vCPU / 1 GiB | ~$0.05/h. The monthly free grant shared with prod and dev usually covers it. `bigger-cpu`: ~$0.11/h. |
| Database (billed per hour it exists) | Basic ~$0.01, S0 ~$0.02, S1 ~$0.04, S2 ~$0.10 |
| Registry (billed per day) | ~$0.17 |
| Telemetry | 0-$5. Usually cents to ~$1; the 5 GB a month that Log Analytics gives free often covers it. Capped at 2 GB. |

**So about $0.25-1.50 a run, and ~$6 at worst.** The real guard against a forgotten group is the always-run delete
job. The budget below is the backstop: `hoss-budget-staging`, on the subscription, filtered to `rg-hoss-staging`.
It outlives the runs and emails at 80% and 100%. A budget inside the group would be deleted with it before Azure
reports the run's cost.

## Safety guarantees

- **Never prod's group.** The workflow creates and deletes only `rg-hoss-staging`, a constant, not an input. The guard refuses prod's group by name (also when `AZURE_RESOURCE_GROUP` is renamed), as well as `rg-hoss-dev` and `rg-hoss-shared`. The delete step checks again, and also checks that the group holds only staging's app.
- **Never prod's address.** The runner only gets the staging app's own Container Apps address. It refuses playhoss.app and the address Azure reports for prod's app. The runner itself also refuses prod hosts (exit 2).
- **Always deleted.** The delete job runs on success, failure, cancel and timeout, unless `keep` is on. Its last step fails loudly if the group neither went away nor is deleting.
- **Prod's logs untouched.** Staging has its own workspace, its own cap and its own Application Insights. It takes nothing from the shared flag store.
- **No owner secrets.** The feedback inbox key is not passed to staging.
- **What the guards don't cover.** The deploy identity is shared with prod and dev and holds Contributor on the subscription. The guards above are code. A grant scoped only to `rg-hoss-staging` can't work: the group is deleted every run, and its role assignments go with it. Azure refuses an assignment on a group that doesn't exist yet. The deploy is a subscription-level deployment (it creates the group). If you want Azure itself to enforce the boundary, use a separate app registration with rights on a permanent, empty `rg-hoss-staging`. The workflow would then empty the group instead of deleting it, and deploy `modules/workload.bicep` at group scope. That is a follow-up if wanted.

## Owner's one-time setup

1. Make sure prod's setup is done (`infra/scripts/owner-setup.sh`, docs/azure-setup-walkthrough.md) and `DEPLOY_ENABLED` is `true`. Staging uses the same identity and subscription.
2. Run `infra/scripts/owner-setup.sh --staging --budget-email <you@example.com>` (`--staging-budget 20` is the default amount). It:
   - creates the GitHub environment `staging`;
   - adds the federated credential `hoss-staging` (`repo:david-acm/hoss:environment:staging`) to the deploy app registration;
   - creates the subscription budget `hoss-budget-staging` filtered to `rg-hoss-staging`.

   Re-running it is safe.
3. Leave the `staging` environment **without required reviewers**. A reviewer would hold every job in it, the delete job included, so an unapproved run would leave staging up. Deployment-branch rules are fine, but they limit which `ref`s can be measured.
4. Check the deploy identity's roles still include Contributor on the subscription (`az role assignment list --assignee <AZURE_CLIENT_ID> --scope /subscriptions/<id>`). Prod and dev already need it.
5. Start a first small run (`-f tables=2 -f duration=00:05:00`). Check that its summary has numbers, its artifact has `metrics/`, and its last job says `rg-hoss-staging` is gone or deleting.

**If something is left behind:** `az group delete -n rg-hoss-staging --yes`. It contains only staging.
