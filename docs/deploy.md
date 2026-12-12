# Deploying Hoss to Azure

Hoss runs as one container app on Azure Container Apps, with Azure SQL as its only store
(Polecat events and documents, plus the Wolverine outbox). Everything lives in one resource
group. One workflow deploys it: `.github/workflows/deploy.yml` (**CD - Deploy**).

The setup follows farkle's (same subscription, same OIDC app registration, Container Apps,
Bicep, `DEPLOY_ENABLED` gate), but it is smaller. Hoss has no persistent/disposable split,
no Key Vault, no passwords, no AVM modules, no approval gate, and one workflow instead of four.

## What gets deployed

| Resource | Name (prod) | Notes |
|---|---|---|
| Resource group | `rg-hoss-prod` | Holds everything. Deleting it removes Hoss completely. |
| User-assigned identity | `id-hoss-prod` | The app's only credential: it pulls the image (AcrPull) and logs in to SQL. |
| Log Analytics | `log-hoss-prod` | Container logs. Retention is 30 days, with a 0.5 GB/day cap. |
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
- **No Key Vault.** The app has no secrets. The connection string names the server and the
  identity's client ID (`Authentication=Active Directory Managed Identity`), so it is a plain
  setting, not a secret.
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
   7. Smoke test: `GET https://<fqdn>/` must answer below 500 within about 5 minutes. The
      app applies its schema at startup, so an answer means it started and its managed
      identity reached SQL.

**Rolling back:** Actions → CD - Deploy → Run workflow → `image_tag = <older sha>`.
This skips the build and rolls to that tag.

## OWNER CHECKLIST

Everything below is configuration in GitHub and Entra. The deploy job stays a no-op until the
last step.

### 1. Repository variables on `david-acm/hoss`

Set these under Settings → Secrets and variables → Actions → **Variables**. **No secrets are
needed.**

| Variable | Value | Where it comes from |
|---|---|---|
| `AZURE_CLIENT_ID` | client ID of the app registration | farkle's **`AZURE_CLIENT_ID`** (the subscription-Owner identity used by farkle's `CD - Infra Deploy`). Do **not** use `AZURE_APP_RELEASE_CLIENT_ID`: it has only AcrPush plus container-app update, and Hoss needs to run ARM and create role assignments. |
| `AZURE_TENANT_ID` | tenant ID | farkle's `AZURE_TENANT_ID` |
| `AZURE_SUBSCRIPTION_ID` | subscription ID | farkle's `AZURE_SUBSCRIPTION_ID` |
| `DEPLOY_ENABLED` | `true` | Set this **last**, after steps 2-4. |

Optional, with their defaults:

| Variable | Default | Notes |
|---|---|---|
| `AZURE_LOCATION` | `eastus2` | Farkle moved to eastus2 because the subscription is offer-restricted in eastus. |
| `AZURE_RESOURCE_GROUP` | `rg-hoss-prod` | |
| `BUDGET_ALERT_EMAIL` | *(empty: no budget)* | One address. |
| `DATABASE_SKU` | `FreeServerless` | `FreeServerless`, `Serverless` or `Basic`; see above. |
| `MIN_REPLICAS` | `0` | `0` or `1`; see above. |

### 2. Federated credential on the existing app registration

On the app registration whose client ID is farkle's `AZURE_CLIENT_ID`, go to Certificates &
secrets → Federated credentials → Add credential → GitHub Actions:

- Organization `david-acm`, repository `hoss`, entity **Branch**, branch `main`
- That gives subject **`repo:david-acm/hoss:ref:refs/heads/main`**, issuer
  `https://token.actions.githubusercontent.com`, audience `api://AzureADTokenExchange`

The same thing from the CLI:

```bash
az ad app federated-credential create --id <AZURE_CLIENT_ID> --parameters '{
  "name": "hoss-main",
  "issuer": "https://token.actions.githubusercontent.com",
  "subject": "repo:david-acm/hoss:ref:refs/heads/main",
  "audiences": ["api://AzureADTokenExchange"]
}'
```

The deploy job uses **no GitHub environment**, so the token subject is the branch, not
`environment:production`. A manual Run workflow on `main` uses the same subject.

### 3. Azure role assignments for that identity

The identity has to do three things. It creates the resource group and runs a
subscription-scope deployment, which needs Contributor (or more) **on the subscription**. It
creates the AcrPull role assignment, which needs Owner, User Access Administrator or
Role Based Access Control Administrator. It runs `az acr build` and edits the SQL firewall,
which Contributor covers.

Farkle's operations notes describe this identity as the **subscription Owner**. If that is
still true, **nothing needs adding**. To check:

```bash
az role assignment list --assignee <AZURE_CLIENT_ID> --all \
  --query "[].{role:roleDefinitionName, scope:scope}" -o table
```

If it is only Contributor, add **Role Based Access Control Administrator**, constrained to the
AcrPull role, on the subscription (or on `rg-hoss-prod` after creating that group by hand).

No Entra (directory) role is needed: the SQL user is created by SID, with no Graph lookup.

### 4. Resource providers (one time; skip any that are already registered)

```bash
for p in Microsoft.App Microsoft.ContainerRegistry Microsoft.Sql Microsoft.OperationalInsights \
         Microsoft.ManagedIdentity Microsoft.Consumption; do az provider register -n "$p"; done
```

Farkle already uses all of these except, most likely, **`Microsoft.Sql`**.

### 5. Turn it on

Set `DEPLOY_ENABLED=true`, then Actions → **CD - Deploy** → Run workflow (or push to `main`).
The first run takes about 10-15 minutes, because the SQL server and the Container Apps
environment are created. Later runs take about 4-6 minutes. The run summary shows the URL.

## What the app has to provide

These are requirements on `src/Hoss.Web`; the infrastructure assumes them.

- It reads `ConnectionStrings:Hoss`. The app setting is `ConnectionStrings__Hoss`.
- **`Microsoft.Data.SqlClient.Extensions.Azure`** must be referenced (same version as
  Microsoft.Data.SqlClient, 7.1.x). SqlClient 7 moved Entra authentication out of the core
  package, and without it `Authentication=Active Directory Managed Identity` fails at runtime.
- It listens on 8080. The image sets `ASPNETCORE_HTTP_PORTS=8080`.
- Pre-generated Wolverine code is committed (Production is `TypeLoadMode.Static`), and the
  schema is applied at startup.
- Tolerating a paused database: the connection string has `Connect Timeout=90`, which covers a
  resume. If startup still fails, Container Apps restarts the container, and the startup probe
  allows 3 minutes.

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
