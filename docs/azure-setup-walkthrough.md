# Azure setup walkthrough (owner steps)

This is the list of things only the repository owner can do to get Hoss running on Azure. You run
every step yourself. Each one is safe to repeat. How the deploy works and why it is built this way is
in [`deploy.md`](deploy.md).

## Quick path: one script

`infra/scripts/owner-setup.sh` runs steps 0-6 below from the terminal. It checks each step first and
only changes what is missing, so it is safe to re-run, and it stops with instructions wherever only the
browser works (an older pay-as-you-go billing account, or several billing profiles to choose from).

```bash
az login                      # farkle's tenant
gh auth login                 # an admin of david-acm/hoss and david-acm/farkle
infra/scripts/owner-setup.sh --budget-email you@example.com
```

Useful options: `--subscription-id <ID>` to use a subscription you already have, `--role owner`
instead of the default least-privilege roles, `--no-deploy` to stop before turning deploys on, and
`--yes` to skip the two confirmations (creating the subscription, starting the deploy). `--help` lists
them all. The steps below explain what it does, and are the manual route if you'd rather click.

Once that has run, `infra/scripts/owner-setup.sh --dev` adds the optional dev environment (step 7).

## What's missing and why

**Done in code (on `main`):**
- `.github/workflows/deploy.yml` (**CD - Deploy**): Bicep check, then deploy infrastructure, create the
  database user, build the image in the registry, roll the app, smoke tests (`/health/ready`, then the
  API), and a separate browser smoke test against the live site. The steps are in
  `.github/workflows/deploy-azure.yml`, shared with **Deploy to dev** (`deploy-dev.yml`, step 7).
- `infra/scripts/smoke-api.sh`: the API smoke test (tested against a local host by
  `tests/scripts/smoke-api.test.sh` in CI).
- `infra/main.bicep` + `infra/modules/workload.bicep` + `infra/env/prod.bicepparam`: one resource group
  (`rg-hoss-prod`) holding an identity, Log Analytics, a container registry, an Entra-only Azure SQL
  server and database, a Container Apps environment and the app, plus an optional budget.
- `infra/sql/grant-app-identity.sql`: makes the app's managed identity a database user.
- `Dockerfile`: the `Hoss.Web` image.

**Only the owner can do these**, because they live in GitHub settings, Entra ID and the Azure
subscription, and the pipeline has no rights there until you grant them:
0. Create a separate Azure subscription for Hoss, in the same tenant as farkle.
1. Give the Hoss repository the IDs of the identity that deploys it (farkle's) and of the new
   subscription.
2. Let that identity accept GitHub tokens from the Hoss repository (a federated credential).
3. Give that identity rights on the new subscription.
4. Register the Azure resource providers Hoss uses on the new subscription.
5. Optionally, set the budget email and sizing variables.
6. Turn the deploy on and run it.

**Why a separate subscription.** Hoss gets its own line on the bill, its own budget and its own
free-database allowance, and nothing it does can touch farkle's resources. It still reuses farkle's
deploy identity (an app registration works in every subscription of its tenant), so there is no new
identity to create or secrets to manage.

Until step 6, the deploy job is skipped (`DEPLOY_ENABLED` is not `true`), so nothing reaches Azure.
Every push to `main` so far has only run the credential-free Bicep check.

## Names used below

| Placeholder | What it is | Where to find it |
|---|---|---|
| `<AZURE_CLIENT_ID>` | Application (client) ID of farkle's deploy app registration | farkle's `AZURE_CLIENT_ID` variable (step 1) |
| `<AZURE_TENANT_ID>` | Directory (tenant) ID | farkle's `AZURE_TENANT_ID` variable |
| `<AZURE_SUBSCRIPTION_ID>` | The **new Hoss subscription** (not farkle's) | created in step 0 |
| `<SP_OBJECT_ID>` | Object ID of that app's **service principal** (enterprise application) | `az ad sp show --id <AZURE_CLIENT_ID> --query id -o tsv` |

The app registration and the service principal have **different** object IDs. Role assignments use
the service principal's ID. The federated-credential commands accept the client ID.

For the CLI commands, sign in first as yourself, with an account that can manage the app registration
and the subscription:

```bash
az login
az account set --subscription <AZURE_SUBSCRIPTION_ID>   # after step 0; skip this line until then
gh auth status        # gh must be signed in as an admin of david-acm/hoss and david-acm/farkle
```

---

## Step 0. Create a separate subscription for Hoss

**Goal:** an empty subscription, in the **same tenant (directory) as farkle**, that only Hoss uses.

The tenant matters: farkle's deploy identity lives in farkle's tenant and can only be given rights on
subscriptions in that tenant. If the new subscription ends up in another directory, steps 1-3 won't
work (see the note at the end of this step).

**First, find out which kind of billing account you have.** How you create a subscription depends on it.

**Portal:** Cost Management + Billing → **Billing scopes**. The account's *Type* column shows one of:
- **Microsoft Customer Agreement** (most accounts opened on azure.com since 2020; the plan is called
  *Microsoft Azure Plan*, which is pay-as-you-go),
- **Microsoft Online Services Program** (older pay-as-you-go accounts, often shown as MOSP), or
- **Enterprise Agreement**.

**CLI:**
```bash
az billing account list --query "[].{name:name, displayName:displayName, type:agreementType}" -o table
```

### If it's a Microsoft Customer Agreement (most likely)

**Portal:**
1. Make sure the directory picker (top right) shows the **same directory as farkle's subscription**.
2. **Subscriptions** → **+ Add**.
3. *Basics*: subscription name `Hoss`; pick the billing account, billing profile and invoice section
   (the defaults are fine for a personal account); *Plan*: **Microsoft Azure Plan**.
4. *Advanced*: **Subscription directory** = farkle's directory. Leave the management group as the default.
5. **Review + create** → **Create**. It shows up under Subscriptions within a few minutes.

You need Owner or Contributor on the invoice section, billing profile or billing account (or the
Azure subscription creator role on the invoice section). The account owner already has that.

**CLI:**
```bash
az extension add --name account
# Find the invoice section's full ID (the billing scope):
az billing profile list --account-name <BILLING_ACCOUNT_NAME> --query "[].{name:name, displayName:displayName}" -o table
az billing invoice section list --account-name <BILLING_ACCOUNT_NAME> --profile-name <BILLING_PROFILE_NAME> \
  --query "[].{id:id, displayName:displayName}" -o table

az account alias create --name hoss \
  --billing-scope "<INVOICE_SECTION_ID>" \
  --display-name "Hoss" --workload Production
```
`<INVOICE_SECTION_ID>` looks like
`/providers/Microsoft.Billing/billingAccounts/<…>/billingProfiles/<…>/invoiceSections/<…>`. The command
prints the new `subscriptionId`. The subscription is created in the tenant you are signed in to, so
run `az login --tenant <AZURE_TENANT_ID>` first if you have more than one.

### If it's an older pay-as-you-go account (MOSP)

**Subscriptions** → **+ Add** starts the process and finishes it at https://signup.azure.com. Some
MOSP accounts can no longer add a second subscription this way: the portal keeps sending you back to
the same page. In that case, open a billing support request (free) and ask for a second pay-as-you-go
subscription, or ask to move the account to a Microsoft Customer Agreement. While you wait, you could
fall back to farkle's subscription: use farkle's `AZURE_SUBSCRIPTION_ID` in step 1 and skip the
"new subscription" parts of steps 3 and 4.

### If it's an Enterprise Agreement

Cost Management + Billing → **Billing scopes** → the enrollment → **Accounts** → your enrollment
account → **+ New Subscription**, or the CLI above with
`--billing-scope "/providers/Microsoft.Billing/billingAccounts/<ENROLLMENT>/enrollmentAccounts/<ACCOUNT>"`.
EA subscriptions can take up to 24 hours to appear.

**Verify:**
```bash
az account list --query "[?name=='Hoss'].{id:id, tenant:tenantId, state:state}" -o table
gh variable get AZURE_TENANT_ID -R david-acm/farkle
```
`state` should be `Enabled`, and `tenant` must equal farkle's `AZURE_TENANT_ID`. Note the `id`: it is
`<AZURE_SUBSCRIPTION_ID>` from here on.

**If the tenants differ:** don't reuse farkle's identity. Either move the subscription into farkle's
directory (Subscriptions → the subscription → **Change directory**; do it now, while it is empty), or
create a new app registration in the subscription's tenant and use its client ID and tenant ID in
step 1 and step 2 instead of farkle's.

**If you skip it:** nothing fails on its own; Hoss simply deploys into whichever subscription step 1
names.

---

## Step 1. Set the Azure IDs in Hoss as repository variables

**Goal:** the Hoss workflow can name the identity, tenant and subscription to log in to. The
client ID and tenant ID come from farkle; the subscription ID is the **new Hoss subscription** from
step 0, not farkle's.

Hoss reads `vars.AZURE_CLIENT_ID`, `vars.AZURE_TENANT_ID` and `vars.AZURE_SUBSCRIPTION_ID`. They must be
**variables, not secrets**: the workflow reads `vars.*`, and a secret with the same name is ignored. They
must be **repository** variables: the deploy job uses no GitHub environment, so it cannot see
environment-scoped variables. These are plain IDs, not credentials. OIDC needs no client secret.

Use farkle's `AZURE_CLIENT_ID`, the identity used by farkle's **CD - Infra Deploy (workload)**. Do
**not** use farkle's `AZURE_APP_RELEASE_CLIENT_ID`. That identity only has AcrPush and container-app
update rights, and Hoss has to run a subscription-scope ARM deployment and create a role assignment.

**Where farkle keeps them.** `infra/OPERATIONS.md` in farkle says they are repository variables, and
its `production` environment also has copies. Look in both places; the values are the same.

**Portal (GitHub):**
1. In `david-acm/farkle`: Settings → Secrets and variables → Actions → **Variables** tab. Read
   `AZURE_CLIENT_ID` and `AZURE_TENANT_ID` under *Repository variables*. If they
   are not there, use Settings → Environments → `production` → *Environment variables*.
2. In `david-acm/hoss`: Settings → Secrets and variables → Actions → **Variables** tab → **New
   repository variable**. Add `AZURE_CLIENT_ID` and `AZURE_TENANT_ID` with farkle's values, and
   `AZURE_SUBSCRIPTION_ID` with the **new subscription's ID** from step 0.

If you prefer to read them from Azure: Entra admin center → App registrations → All applications →
the app → **Overview** shows "Application (client) ID" and "Directory (tenant) ID". Portal →
Subscriptions shows the "Subscription ID".

**CLI:**
```bash
for v in AZURE_CLIENT_ID AZURE_TENANT_ID; do
  gh variable set "$v" -R david-acm/hoss --body "$(gh variable get "$v" -R david-acm/farkle)"
done
gh variable set AZURE_SUBSCRIPTION_ID -R david-acm/hoss --body "<AZURE_SUBSCRIPTION_ID>"   # the new one
# If farkle only has them in the production environment, add: gh variable get "$v" -R david-acm/farkle --env production
```

**Verify:**
```bash
gh variable list -R david-acm/hoss           # the three names, with non-empty values
az ad sp show --id "$(gh variable get AZURE_CLIENT_ID -R david-acm/hoss)" --query displayName -o tsv
```
The second command should print the display name of farkle's deploy app. Check that
`AZURE_SUBSCRIPTION_ID` in hoss is **different** from farkle's.

**If you skip it:** the **Azure login (OIDC)** step fails straight away. The azure/login action
reports that `client-id` and `tenant-id` are required, or that it found no credentials.

---

## Step 2. Add a federated credential for the Hoss repository

**Goal:** Entra ID accepts GitHub's OIDC token from Hoss's deploy job and swaps it for an Azure token
for farkle's app registration.

**Which subject.** The subject in the token has to match a federated credential exactly. Patterns are
not supported. From `deploy.yml`:

| Trigger | Does it log in to Azure? | Token subject |
|---|---|---|
| `push` to `main` | yes (job `deploy`) | `repo:david-acm/hoss:ref:refs/heads/main` |
| `workflow_dispatch` run from `main` | yes (job `deploy`) | `repo:david-acm/hoss:ref:refs/heads/main` (the same) |
| `workflow_dispatch` run from another branch | yes | `repo:david-acm/hoss:ref:refs/heads/<branch>`: **no match**, so it fails |
| `pull_request` | no: only `validate`, which has no credentials | not needed |

The `deploy` job has no `environment:`, so the subject is the branch, not
`environment:production` (that is farkle's subject). **One credential, for branch `main`, covers
everything.** Always choose `main` under "Use workflow from" when you run it by hand.

Farkle's existing credential (`repo:david-acm/farkle:environment:production`) stays as it is.

**Portal (Entra admin center or Azure portal → Microsoft Entra ID):**
1. App registrations → **All applications** → open the app whose Application (client) ID is
   `<AZURE_CLIENT_ID>`.
2. **Certificates & secrets** → **Federated credentials** tab → **Add credential**.
3. Federated credential scenario: **GitHub Actions deploying Azure resources**.
4. Organization `david-acm`, Repository `hoss`, Entity type **Branch**, GitHub branch name `main`.
5. Name: `hoss-main`. Check that the fields filled in for you read: issuer
   `https://token.actions.githubusercontent.com`, subject `repo:david-acm/hoss:ref:refs/heads/main`,
   audience `api://AzureADTokenExchange`.
6. **Add**.

**CLI:**
```bash
az ad app federated-credential create --id <AZURE_CLIENT_ID> --parameters '{
  "name": "hoss-main",
  "issuer": "https://token.actions.githubusercontent.com",
  "subject": "repo:david-acm/hoss:ref:refs/heads/main",
  "audiences": ["api://AzureADTokenExchange"]
}'
```
(`--id` accepts the client ID or the app's object ID.)

**Verify:**
```bash
az ad app federated-credential list --id <AZURE_CLIENT_ID> --query "[].{name:name, subject:subject}" -o table
```
`hoss-main` should be listed with the exact subject above: no trailing space, and `refs/heads/main`
rather than `main`. An app registration holds at most 20 federated credentials.

**If you skip it (or the subject is wrong):** the **Azure login (OIDC)** step fails with
`AADSTS700213: No matching federated identity record found for presented assertion subject` (older
messages say `AADSTS70021: No matching federated identity record found for presented assertion`).
The message shows the subject GitHub sent, so compare it with the credential.

---

## Step 3. Give the identity rights on the new subscription

**Goal:** the identity can create the resource groups, deploy into them, and create two role
assignments (the app identity's AcrPull on the new registry and its App Configuration Data Reader on the
shared feature-flag store, [`feature-flags.md`](feature-flags.md)).

| The pipeline does | Rights needed |
|---|---|
| `az deployment sub create` (creates `rg-hoss-prod` and everything in it, including the budget) | Contributor on the subscription |
| Bicep's `identityAcrPull` and `appConfigReader` role assignments | `Microsoft.Authorization/roleAssignments/write`: Owner, User Access Administrator, or Role Based Access Control Administrator |
| `az acr build`, SQL firewall rules, `az containerapp update` | Contributor |
| Registers providers that are missing during deployment | `*/register/action`, which Contributor has |

No Entra (directory) role is needed. The SQL server's admin is set from the client ID, and the
database user is created by SID, so nothing looks the identity up in Microsoft Graph.

**This step is required for a new subscription.** Farkle's identity has rights on farkle's
subscription only; on the new one it has none until you add them. Pick one of these two setups
(farkle's `infra/README.md` describes the same two):

- **Simple: Owner** on the new subscription. Fine for a subscription that only holds Hoss.
- **Least privilege: Contributor + Role Based Access Control Administrator**, with a condition that
  lets it assign only **AcrPull** (`7f951dda-4ed3-4680-a7ca-43fe172d538d`) and **App Configuration Data
  Reader** (`516239f1-63e1-4d78-a4de-a74fb236a071`), the two roles Hoss assigns. An identity set up before
  the feature flags may assign AcrPull only: rerun `infra/scripts/owner-setup.sh`, which widens the
  condition in place, or the deploy fails at the `appConfigReader` assignment.

First get the service principal's object ID:
```bash
SP=$(az ad sp show --id <AZURE_CLIENT_ID> --query id -o tsv)
SUB=/subscriptions/<AZURE_SUBSCRIPTION_ID>
```

**Simple (Owner):**
```bash
az role assignment create --assignee-object-id "$SP" --assignee-principal-type ServicePrincipal \
  --role Owner --scope "$SUB"
```

**Least privilege:**
```bash
az role assignment create --assignee-object-id "$SP" --assignee-principal-type ServicePrincipal \
  --role Contributor --scope "$SUB"

az role assignment create --assignee-object-id "$SP" --assignee-principal-type ServicePrincipal \
  --role "Role Based Access Control Administrator" --scope "$SUB" \
  --condition-version 2.0 \
  --condition "((!(ActionMatches{'Microsoft.Authorization/roleAssignments/write'})) OR (@Request[Microsoft.Authorization/roleAssignments:RoleDefinitionId] ForAnyOfAnyValues:GuidEquals {7f951dda-4ed3-4680-a7ca-43fe172d538d, 516239f1-63e1-4d78-a4de-a74fb236a071})) AND ((!(ActionMatches{'Microsoft.Authorization/roleAssignments/delete'})) OR (@Resource[Microsoft.Authorization/roleAssignments:RoleDefinitionId] ForAnyOfAnyValues:GuidEquals {7f951dda-4ed3-4680-a7ca-43fe172d538d, 516239f1-63e1-4d78-a4de-a74fb236a071}))"
```

**Portal:** Subscriptions → **Hoss** → **Access control (IAM)** → **Add** → **Add role assignment**.
- Owner: *Privileged administrator roles* → **Owner** → Members: *User, group, or service principal* →
  select farkle's deploy app → *Conditions*: keep the recommended "Allow user to assign all roles
  except privileged administrator roles" (AcrPull and App Configuration Data Reader are not among those).
- Least privilege: add **Contributor** the same way, then **Role Based Access Control Administrator** →
  Conditions: "Allow user to only assign selected roles" → **AcrPull** and **App Configuration Data Reader**.

You need Owner (or User Access Administrator) on the new subscription to do this. As its creator you
have it.

**Verify:**
```bash
az role assignment list --assignee <AZURE_CLIENT_ID> --scope /subscriptions/<AZURE_SUBSCRIPTION_ID> \
  --query "[].{role:roleDefinitionName, scope:scope}" -o table
```
**Expected:** `Owner`, or `Contributor` plus `Role Based Access Control Administrator`, at
`/subscriptions/<AZURE_SUBSCRIPTION_ID>`. Role assignments can take a few minutes to take effect.

**If you skip it (and the rights are missing):** the **Deploy infrastructure (Bicep)** step fails.
`AuthorizationFailed ... does not have authorization to perform action
'Microsoft.Authorization/roleAssignments/write'` means the role-assignment right is missing.
`... 'Microsoft.Resources/subscriptions/resourcegroups/write'` (or `.../deployments/write`) means
Contributor is missing. A login that works but then reports "No subscriptions found" also means the
identity has no role on the subscription.

---

## Step 4. Register the resource providers

**Goal:** the new subscription may create every resource type in the Bicep. A new subscription has
almost nothing registered, so register all seven. Run the commands with the new subscription selected
(`az account set --subscription <AZURE_SUBSCRIPTION_ID>`), or pick it in the portal.

When Bicep deploys a resource type, ARM usually registers its provider by itself, since the identity
has `register/action`. Registering them up front removes the occasional first-deploy
`MissingSubscriptionRegistration`, and doing it yourself is quicker than waiting for a failed run.

| Provider | Used for |
|---|---|
| `Microsoft.Sql` | SQL server, database, firewall rules |
| `Microsoft.App` | Container Apps environment and app |
| `Microsoft.ContainerRegistry` | Registry and `az acr build` |
| `Microsoft.OperationalInsights` | Log Analytics workspace |
| `Microsoft.Insights` | Application Insights (telemetry, [`docs/telemetry.md`](telemetry.md)) |
| `Microsoft.ManagedIdentity` | User-assigned identity |
| `Microsoft.Consumption` | Budget (only if `BUDGET_ALERT_EMAIL` is set) |

(`Microsoft.Resources` and `Microsoft.Authorization` are always registered.)

**Portal:** Subscriptions → **Hoss** → Settings → **Resource providers** → search for each
one → select it → **Register**. The status goes from *Registering* to *Registered* within a few
minutes.

**CLI:**
```bash
for p in Microsoft.Sql Microsoft.App Microsoft.ContainerRegistry Microsoft.OperationalInsights \
         Microsoft.Insights Microsoft.ManagedIdentity Microsoft.Consumption; do
  az provider register --namespace "$p" --wait
done
```

**Verify:**
```bash
for p in Microsoft.Sql Microsoft.App Microsoft.ContainerRegistry Microsoft.OperationalInsights \
         Microsoft.Insights Microsoft.ManagedIdentity Microsoft.Consumption; do
  printf '%-32s %s\n' "$p" "$(az provider show -n "$p" --query registrationState -o tsv)"
done
```
All seven should say `Registered`.

**If you skip it:** **Deploy infrastructure (Bicep)** may fail with
`MissingSubscriptionRegistration: The subscription is not registered to use namespace 'Microsoft.Sql'`
(or `NoRegisteredProviderFound`). Register the provider, then re-run the workflow.

---

## Step 5. Optional variables

**Goal:** adjust region, names, cost alerts and sizing. Set these **before the first deploy**. Region
and resource group are hard to change afterwards.

All but one are repository variables (Settings → Secrets and variables → Actions → Variables), set the same way
as in step 1. `BUDGET_ALERT_EMAIL` is a repository **secret** (the **Secrets** tab beside it), so GitHub masks the address in
every log.

| Variable | Default | When to set it |
|---|---|---|
| `BUDGET_ALERT_EMAIL` (secret) | empty, so **no budget and no alerts are created** | Recommended. One address; it gets an email at 80% and 100% of $30/month for `rg-hoss-prod`, and the prod uptime and error alerts ([deploy.md](deploy.md#uptime-and-error-alerts), [runbook.md](runbook.md)). |
| `AVAILABILITY_TEST` | unset: **off**, no uptime test and no site-down alert (the 5xx and exception alerts still run) | `true` turns on the prod availability test (every 5 minutes) and its site-down alert: do it before App Store submission. About $31 a month of test runs ([deploy.md](deploy.md#uptime-and-error-alerts)). |
| `AZURE_LOCATION` | `eastus2` | Leave it unless you have a reason. Farkle's subscription was offer-restricted in `eastus` for some services, and a new subscription on the same account usually has the same restrictions. Changing it after the first deploy fails, because the resource group already exists in the old region. |
| `AZURE_RESOURCE_GROUP` | `rg-hoss-prod` | Leave it. A new name later creates a second, separate copy of everything. |
| `DATABASE_SKU` | unset: `S0`, from `infra/env/prod.bicepparam` | `Serverless` only to go back to serverless, and only together with `MIN_REPLICAS=0` (see the rollback in `deploy.md`). Not `FreeServerless` for the existing database: the free offer only applies to a database when it is first created, and one that left it can't rejoin. |
| `MIN_REPLICAS` | unset: `1`, from `infra/env/prod.bicepparam`: always on, at the idle rate while it is quiet ([deploy.md](deploy.md#always-on)) | `0` goes back to scaling to zero after an hour without traffic. Never pair a warm app (or the hour's cooldown) with a serverless database: a running app keeps it online. |

```bash
gh secret set BUDGET_ALERT_EMAIL -R david-acm/hoss     # asks for the address
# gh variable set MIN_REPLICAS -R david-acm/hoss --body 0
```

**Verify:** `gh variable list -R david-acm/hoss` and `gh secret list -R david-acm/hoss` (names only).

**If it was a variable before:** copy it, and once a deploy has gone through, delete the variable: a branch from before the
change would still read it when it is deployed to dev.
Until the secret is there, prod and dev deploys stop at their plan, before the infrastructure or the app changes.

```bash
gh variable get BUDGET_ALERT_EMAIL -R david-acm/hoss | gh secret set BUDGET_ALERT_EMAIL -R david-acm/hoss
gh variable delete BUDGET_ALERT_EMAIL -R david-acm/hoss     # after the next deploy
```

**If you skip it:** nothing fails. You get the defaults and no budget email.

---

## Step 6. Turn it on and run the first deploy

**Goal:** `DEPLOY_ENABLED=true`, then one manual run that provisions everything and starts the app.

Set it **last**. From then on, every push to `main` that touches `src/**`, `infra/**`, the
`Dockerfile`, the build props or the workflow deploys automatically. It must be a **repository**
variable: the job's `if:` is evaluated before any environment, so an environment-scoped
`DEPLOY_ENABLED` silently skips the job.

**Portal:** Settings → Secrets and variables → Actions → Variables → New repository variable →
`DEPLOY_ENABLED` = `true`. Then Actions → **CD - Deploy** → **Run workflow** → Use workflow from
**`main`** → leave `image_tag` empty → **Run workflow**.

**CLI:**
```bash
gh variable set DEPLOY_ENABLED -R david-acm/hoss --body true
gh workflow run deploy.yml -R david-acm/hoss --ref main
gh run watch -R david-acm/hoss "$(gh run list -R david-acm/hoss --workflow deploy.yml -L 1 --json databaseId -q '.[0].databaseId')"
```

### What the first run does

The times below are estimates; no deploy of Hoss has run yet. Expect about 15-25 minutes in total for
the first run and 4-6 minutes for later ones. The job's timeout is 40 minutes.

| # | Step | What happens | Roughly |
|---|---|---|---|
| 1 | **Bicep build + lint** (job `validate`) | Compiles the template and parameter file. No credentials. | < 1 min |
| 2 | **Azure login (OIDC)** | Token exchange via the federated credential (steps 1-2). | seconds |
| 3 | **Read current state** | `rg-hoss-prod` doesn't exist yet, so it logs `Current image: <none, first deploy>`. | seconds |
| 4 | **Deploy infrastructure (Bicep)** | Creates the resource group, identity, Log Analytics, Application Insights, registry, SQL server + database, Container Apps environment and the AcrPull assignment. The **container app is skipped** because there is no image yet. The SQL server and the Container Apps environment take the longest. | 5-10 min |
| 5 | **Azure login (refresh for SQL)** | Fresh token for the SQL step. | seconds |
| 6 | **Open the SQL firewall to this runner** | Temporary rule `gha-<run id>`. | < 1 min |
| 7 | **Grant the app identity its database user** | Downloads go-sqlcmd and runs `grant-app-identity.sql` as the SQL Entra admin (this identity). Up to 6 tries, 20 s apart, while a paused database resumes. | 1-3 min |
| 8 | **Close the SQL firewall** | Always runs. | seconds |
| 9 | **Build image in ACR** | `az acr build` → `hoss-web:<sha>` and `hoss-web:latest`. | 3-6 min |
| 10 | **Roll the app to the new image** | First run: the same Bicep again, now with the image, which creates `ca-hoss-web-prod`. Later runs: `az containerapp update --image`. | 2-4 min (first), < 1 min (later) |
| 11 | **Wait for /health/ready** | `infra/scripts/wait-ready.sh https://<fqdn>`: `GET /health/ready` up to 20 times, 15 s apart, until it answers 200 (the app started and can read the event store). | 1-5 min |
| 12 | **API smoke test** | `infra/scripts/smoke-api.sh https://<fqdn>`: creates a game, four players `smoke-<run id>-1..4` join (two per team) and ready up, the dealer (read from `GET /api/games/{id}`) deals, and each player's `GET /api/games/{id}?playerId=N` must show stage `Bidding` and 6 cards. Then `POST /hubs/game/negotiate?negotiateVersion=1` must return a `connectionId` and `connectionToken`. Creating the game and the reads retry up to 8 times, 15 s apart, on no answer, a 5xx or a 409. The game id goes to the run summary. | < 1 min (up to 2 if the database resumes) |
| 13 | **Browser smoke test (live site)** (job `live-smoke`) | Runs after `deploy` once the app rolled: builds `tests/Hoss.E2eTests`, installs Chromium as CI does, and runs `SmokeShould` (create → join → ready → deal → bid → play a card, with screenshots at three viewports) against `https://<fqdn>` via `HOSS_BASE_URL`. Uploads `live-smoke-<run id>` (screenshots + TRX, 7 days). It can fail the run but not the deploy, which is already done. | 3-5 min |

### What to watch for

- The step summary for step 4 shows nothing until ARM finishes. To follow it live: portal → Resource
  groups → `rg-hoss-prod` → **Deployments** (or Subscriptions → Deployments for `hoss-<run id>-1`).
- Step 7 should print `Created database user id-hoss-prod.` the first time, and `... already exists`
  on later runs. A `::warning::sqlcmd attempt N failed` followed by success is normal while the
  database resumes.
- Step 11 prints `attempt N: HTTP 000` while the container starts, then a 200 (or another 2xx-4xx).
- Step 12 prints one line per stage (`game 123456 created`, `four players joined`, …) and ends with
  `API smoke test passed (game 123456)`.
- Each deploy leaves two small games in the production database: the API smoke game (players
  `smoke-<run id>-1..4`, dealt, waiting for bids) and the browser smoke game (Alice, Bob, Carol, Dave,
  one card played).

### Finding the URL

The URL looks like `https://ca-hoss-web-prod.<random-name>.eastus2.azurecontainerapps.io`. The middle
part is the Container Apps environment's generated default domain. It is fixed for as long as the
environment exists, and it changes if you delete and recreate the resource group.

- **Run summary:** the run's Summary page shows `Hoss deployed: https://...` with the image tag.
- **Portal:** Resource groups → `rg-hoss-prod` → `ca-hoss-web-prod` → Overview → **Application Url**.
- **CLI:**
  ```bash
  az containerapp show -g rg-hoss-prod -n ca-hoss-web-prod --query properties.configuration.ingress.fqdn -o tsv
  ```

With the defaults (an app that is always on, an S0 database that never pauses) no visit waits for a start. With
`MIN_REPLICAS=0` the first request after an hour without traffic waits about 20 s while the container starts.
(The very first deploy can take longer: the schema is created at startup.)

---

## Step 7. Optional: the dev environment

**Goal:** a second site, `rg-hoss-dev`, that any branch can be deployed to by hand from the Actions tab
before it merges. How it works, its cost and teardown: [`deploy.md`](deploy.md#the-dev-environment).
Do this after step 6 (it reuses the same variables, identity, roles and providers, all of which already
cover the whole subscription) and after the PR adding `deploy-dev.yml` has merged.

**One command:**
```bash
infra/scripts/owner-setup.sh --dev          # add --no-deploy to stop before the first dev deploy
```
It creates the GitHub environment `dev`, adds the federated credential `hoss-dev` with subject
`repo:david-acm/hoss:environment:dev` to the same app registration (skipping whatever already exists),
then runs Deploy to dev from `main` and prints the dev URL.

**By hand:**
```bash
gh api --method PUT repos/david-acm/hoss/environments/dev
az ad app federated-credential create --id <AZURE_CLIENT_ID> --parameters '{
  "name": "hoss-dev",
  "issuer": "https://token.actions.githubusercontent.com",
  "subject": "repo:david-acm/hoss:environment:dev",
  "audiences": ["api://AzureADTokenExchange"]
}'
gh workflow run deploy-dev.yml -R david-acm/hoss --ref main
```
Portal: Settings → Environments → **New environment** → `dev`; and Entra ID → App registrations → the
deploy app → Certificates & secrets → Federated credentials → **Add credential** → GitHub Actions,
entity type **Environment**, environment `dev`, name `hoss-dev`.

**The first dev deploy** runs the same steps as step 6 against `rg-hoss-dev`, so it also takes about
15-25 minutes (the container app is created on the second Bicep pass) and later ones 4-6 minutes. The
summary prints `Hoss deployed to dev: https://ca-hoss-web-dev...` with the branch and SHA.

**Verify:** `az ad app federated-credential list --id <AZURE_CLIENT_ID> --query "[].subject" -o tsv`
lists both `...:ref:refs/heads/main` and `...:environment:dev`.

**If it fails at Azure login with `AADSTS700213`:** the `hoss-dev` credential is missing or its subject
is not exactly `repo:david-acm/hoss:environment:dev`.

---

## Troubleshooting

Find the failing step in the run log, then look up the message here.

### `AADSTS700213` / `AADSTS70021`: no matching federated identity record
*Step:* **Azure login (OIDC)**. The subject GitHub sent has no matching credential on the app. Check:
the credential is on the app registration whose client ID is in `AZURE_CLIENT_ID` (step 1 and step 2
must name the same app); its subject is exactly `repo:david-acm/hoss:ref:refs/heads/main`; and the run
was started from `main` (Deploy to dev: `repo:david-acm/hoss:environment:dev`, from any branch; step 7). `AADSTS700211` means the issuer is wrong (it must be
`https://token.actions.githubusercontent.com`). `AADSTS70025` means the app has no federated
credentials at all.

### `AuthorizationFailed` on `Microsoft.Authorization/roleAssignments/write`
*Step:* **Deploy infrastructure (Bicep)**, resource `identityAcrPull`. The identity can create
resources but not role assignments. Grant it as in step 3, wait a couple of minutes for the assignment
to take effect, then re-run. The rest of the deployment is idempotent, so a re-run carries on from
where it stopped.

### `MissingSubscriptionRegistration` / `NoRegisteredProviderFound`
*Step:* **Deploy infrastructure (Bicep)**. Register the namespace the message names (step 4), then
re-run.

### `LocationIsOfferRestricted` or a SKU or region refusal
*Step:* **Deploy infrastructure (Bicep)**. The subscription can't create that resource in that region.
If it happens on the first deploy, delete `rg-hoss-prod`, set `AZURE_LOCATION` to another region, and
re-run.

### The free database can't be created
*Step:* **Deploy infrastructure (Bicep)**, resource `database`. A subscription can have at most 10
free-offer databases. Prod no longer takes one (it is `S0`); dev does. If the subscription has run out,
delete an unused free database (its slot frees within an hour) and re-run.

### "Leave the free database offer" fails
*Step:* **Leave the free database offer**, which runs only while prod's database is still on the free offer
([`deploy.md`](deploy.md#leaving-the-free-offer-prods-one-time-move-to-basic)). Nothing has changed if
`az sql db update` itself failed: re-run. If it reports the database still on the free offer, check portal →
the database → **Compute + storage**: the **Free tier** toggle should be off. Don't move the tier by hand
while it is on.

### SQL firewall or login failures in "Grant the app identity its database user"
- `Client with IP address '...' is not allowed to access the server` (error 40615): the firewall rule
  from the step before is missing. Check that **Open the SQL firewall to this runner** succeeded.
- `Database '...' on server '...' is not currently available` (40613): the database is resuming, and
  the retry loop normally rides it out. If all 6 tries fail, check the database in the portal. On
  dev's `FreeServerless` database, if the monthly free allowance is used up, the database stays **paused until the
  1st of next month** (Overview → "Free amount remaining"). Wait, or move to a paid SKU.
- `Login failed for user '<token-identified principal>'` (18456): the token is not the SQL server's
  Entra admin. The admin is set from `AZURE_CLIENT_ID` at Bicep time. Check portal → the SQL server →
  **Microsoft Entra ID**: the admin should be `hoss-deployer`, the deploying app. If someone changed it
  by hand, re-run the workflow; the Bicep step puts it back.
- `sqlcmd: command not found`, or a download failure: the step fetches go-sqlcmd from GitHub releases.
  Re-run.

### The image build fails: `NETSDK1004`
*Step:* **Build image in ACR**. A project that `Hoss.Web` references is missing from the `Dockerfile`'s
restore step (each `src/*/…csproj` it depends on needs its own `COPY` line before `dotnet restore`).
Add the line, merge, and re-run. If the app did not exist yet, the next run creates it with the Bicep
path again. Nothing has to be cleaned up.

### Wait for /health/ready: `did not answer 200 after 20 attempts`
*Step:* **Wait for /health/ready**. It gives up after 20 tries (5-15 minutes). The last status says
which way it failed: `000` (no answer) means the app did not start or is not reachable; `503` means it
runs but can't reach SQL. Look at the app:
```bash
az containerapp logs show -g rg-hoss-prod -n ca-hoss-web-prod --type console --tail 200
az containerapp revision list -g rg-hoss-prod -n ca-hoss-web-prod -o table
az sql db show -g rg-hoss-prod -s "$(az sql server list -g rg-hoss-prod --query '[0].name' -o tsv)" -n sqldb-hoss --query status -o tsv
```
- **Database `Paused` or `Resuming`, logs show connection timeouts:** a serverless database (dev, or prod
  rolled back to serverless) resuming from pause, or a free one paused for the rest of the month (above);
  prod's S0 database never pauses. The startup probe allows 3 minutes, and
  Container Apps restarts the container. Re-run the workflow once the database is `Online`. Only the
  roll and the checks after it repeat; the image is rebuilt with the same tag.
- **`Login failed for user '<token-identified principal>'` in the app logs:** the database user is
  missing. Check that step 7 succeeded in this run.
- **`AssertAllPreGeneratedTypesExist` / missing generated type:** `src/Hoss.Web/Internal/Generated`
  is out of date. Run `codegen write` and commit; CI's drift check should catch this first.
- **Revision stuck `Activating` with image pull errors:** the AcrPull assignment had not taken effect
  yet. Re-run.

### API smoke test fails
*Step:* **API smoke test**. The new image is already live; this says it does not work end to end. The
error names the stage that failed, the URL, the HTTP status and the response body, for example:
```
::error::Deal: POST https://<fqdn>/api/games/350166/hands answered HTTP 400: {"title":"NotDealer",...}
```
- **`Create game: ... HTTP 000` or `5xx` after 8 tries:** the app or the database is not answering.
  Same checks as for `/health/ready` above (logs, revision, database status).
- **`HTTP 404` / `405` on a route:** a route changed and `infra/scripts/smoke-api.sh` was not updated
  (or the reverse). CI's `e2e` job runs the script against the PR's host, so this should be caught
  before merge.
- **`HTTP 400` with a ProblemDetails title** (`NotDealer`, `TeamFull`, …): a game rule changed what the
  smoke path may do. Fix the script or the rule, whichever is wrong.
- **`After the deal: expected stage Bidding`** or **`6 cards`:** the deal itself is wrong. Reproduce
  locally: `bash tests/scripts/smoke-api.test.sh` (Docker running; builds nothing, so
  `dotnet build src/Hoss.Web -c Release` first).
- **`SignalR negotiate`:** the hub is not mapped or the ingress blocks it; the UI will not update live.

To rerun just the check against the live site from your machine:
`bash infra/scripts/smoke-api.sh https://<fqdn>` (needs curl and jq).

### Browser smoke test (live site) fails
*Job:* **Browser smoke test (live site)**. The deploy already finished. Download the
`live-smoke-<run id>` artifact: `screenshots/` shows how far the path got, `trx/live-smoke.trx` has the
failing assertion. If the API smoke test passed and this did not, the break is in the UI or SignalR.
A `TimeoutException` waiting for a selector right after a resume can be a cold start: re-run the job.
To run it yourself: `HOSS_BASE_URL=https://<fqdn> dotnet test tests/Hoss.E2eTests --filter
"FullyQualifiedName~Hoss.E2eTests.SmokeShould"` (with a Chromium installed, see CLAUDE.md).

### The run never starts the `deploy` job
`DEPLOY_ENABLED` is missing, isn't exactly `true`, or is an environment variable instead of a
repository variable. Pull requests never deploy; that is by design.

---

## Rollback and teardown

**Roll back the app** to an earlier image: Actions → CD - Deploy → Run workflow (from `main`) →
`image_tag` = the git SHA of an earlier deploy. Or use
`gh workflow run deploy.yml -R david-acm/hoss --ref main -f image_tag=<sha>`. To list the tags that
exist: `az acr repository show-tags -n <registry> --repository hoss-web -o table`.

**Remove Hoss from Azure completely:**
1. Set `DEPLOY_ENABLED` to `false` (or delete it), so the next push doesn't recreate everything.
2. `az group delete -n rg-hoss-prod --yes`, or in the portal: Resource groups → `rg-hoss-prod` →
   **Delete resource group**. This deletes the database and every game in it. There is no Key Vault,
   so there is nothing soft-deleted to purge.
3. If you set up dev (step 7): `az group delete -n rg-hoss-dev --yes` as well, and optionally delete the
   `hoss-dev` credential and the `dev` environment. Deleting only `rg-hoss-dev` removes dev and leaves
   prod running.
4. Optional: remove the `hoss-main` federated credential
   (`az ad app federated-credential delete --id <AZURE_CLIENT_ID> --federated-credential-id hoss-main`)
   and the Hoss repository variables. Farkle is not affected either way.
5. Optional: cancel the Hoss subscription (Subscriptions → **Hoss** → **Cancel subscription**) once the
   resource group is gone. Cancelling stops all billing on it; Azure deletes it after 90 days, and you
   can reactivate it until then.

Re-enabling later reruns the first-deploy path. The registry and SQL server get the same names,
because the suffix comes from the resource group ID. The new database is created as `S0`, the
parameter file's default (a new one could take the free offer, with `DATABASE_SKU=FreeServerless`).

## What it costs

From [`deploy.md`](deploy.md#always-on), with the defaults (`S0` database, the app always on): **about $37 to $49 a
month**, ~$15 for the S0 database, ~$5 for the Basic container registry, and about $17 to $29 for the app. That is an
estimate from a few readings; if Azure never counts the app as idle it is about $54. The $30 budget's 80% and 100%
emails (`BUDGET_ALERT_EMAIL`) come every month at that level; `monthlyBudgetAmount` in `infra/env/prod.bicepparam` moves it.
Don't combine a serverless database with an app that is always on, or with a long cooldown: on `Serverless` that is
about $190 a month. Because Hoss has its own
subscription, its costs show up separately from farkle's in Cost Management and on the invoice. The
optional dev environment (step 7) adds about $5 a month (its own registry; free database, scale to zero
after 5 minutes), with its own $10 budget.

## Microsoft Learn references

- Federated credential on an app registration (portal + `az ad app federated-credential create`, subject formats): https://learn.microsoft.com/entra/workload-id/workload-identity-federation-create-trust
- Azure Login action with OpenID Connect: https://learn.microsoft.com/azure/developer/github/connect-from-azure-openid-connect
- GitHub subject formats (environment / ref / pull_request): https://learn.microsoft.com/azure/app-service/deploy-github-actions#manually-set-up-a-github-actions-workflow
- `AADSTS700211` / `700213` / `70021` / `70025` meanings: https://learn.microsoft.com/azure/devops/pipelines/release/troubleshoot-workload-identity#error-messages
- Registering resource providers, auto-registration, `register/action` in Contributor: https://learn.microsoft.com/azure/azure-resource-manager/management/resource-providers-and-types#register-resource-provider
- `MissingSubscriptionRegistration` and the portal / CLI fix: https://learn.microsoft.com/azure/azure-resource-manager/troubleshooting/error-register-resource-provider
- `az provider register --wait`: https://learn.microsoft.com/cli/azure/provider
- Azure SQL free offer (100,000 vCore-s, 10 per subscription, pause until next month, new databases only): https://learn.microsoft.com/azure/azure-sql/database/free-tier and https://learn.microsoft.com/azure/azure-sql/database/free-tier-faq
- Budget resource (`Microsoft.Consumption/budgets@2026-06-01`, start date rules): https://learn.microsoft.com/azure/templates/microsoft.consumption/budgets
- Create a Microsoft Customer Agreement subscription (portal): https://learn.microsoft.com/azure/cost-management-billing/manage/create-subscription
- Create a subscription with `az account alias create` (MCA billing scope): https://learn.microsoft.com/azure/cost-management-billing/manage/programmatically-create-subscription-microsoft-customer-agreement
- EA subscriptions: https://learn.microsoft.com/azure/cost-management-billing/manage/direct-ea-administration#add-a-subscription
- Identify your billing account type: https://learn.microsoft.com/azure/cost-management-billing/manage/view-all-accounts
