using '../main.bicep'

// Values the pipeline supplies come from environment variables (set in
// .github/workflows/deploy.yml from repository variables); the rest are fixed here.
param location = readEnvironmentVariable('AZURE_LOCATION', 'eastus2')
param resourceGroupName = readEnvironmentVariable('AZURE_RESOURCE_GROUP', 'rg-hoss-prod')
param environmentName = 'prod'
param namePrefix = 'hoss'

param containerImage = readEnvironmentVariable('CONTAINER_IMAGE', '')
param sqlAdminClientId = readEnvironmentVariable('SQL_ADMIN_CLIENT_ID', '')

// 0 = scale to zero once the app has had no traffic for scaleToZeroAfterSeconds, then a cold start of about 20 s.
// 1 = always warm. An S0 database (Standard, 10 DTU, always on, about $15/month) never pauses, so a visit to a
// sleeping app waits only for the app. S0 over Basic: the staging load test of 2026-12-22 (wiki
// "Load test summary") saturated S0 at about 25 tables; Basic is good for about 10 (docs/table-limits.md).
// The repository variables override both (docs/deploy.md); an unset variable arrives as an empty string, hence
// the empty() fallbacks rather than readEnvironmentVariable's own.
var minReplicasOverride = readEnvironmentVariable('MIN_REPLICAS', '')
var databaseSkuOverride = readEnvironmentVariable('DATABASE_SKU', '')
param minReplicas = empty(minReplicasOverride) ? 0 : int(minReplicasOverride)
param databaseSku = empty(databaseSkuOverride) ? 'S0' : databaseSkuOverride
// 10 minutes (the owner's choice, December 29, 2026; an hour before): about half the app's cost, and more visits meet the
// cold start. A player at a table is not traffic by itself: Hoss.Web's StayAwake keeps the app up for them, and asks every
// 2 minutes, so don't go below 5 minutes (docs/deploy.md#a-quiet-table). Prod's sleep setting is this line alone.
param scaleToZeroAfterSeconds = 600

// $30: a typical month on S0 is about $20-22 (docs/deploy.md#database-sku-and-replicas), so $20 would email every month.
param monthlyBudgetAmount = 30
param budgetAlertEmail = readEnvironmentVariable('BUDGET_ALERT_EMAIL', '')
param budgetStartDate = readEnvironmentVariable('BUDGET_START_DATE', '')

// The owner's feedback inbox key (repository secret FEEDBACK_INBOX_KEY, set by owner-setup.sh --inbox-key); empty: off.
param feedbackInboxKey = readEnvironmentVariable('FEEDBACK_INBOX_KEY', '')

// The custom domain (docs/deploy.md#custom-domain). DNS is at the registrar (Porkbun); the deploy reads the issued
// managed certificate's id into CUSTOM_DOMAIN_CERTIFICATE_ID (empty until the first deploy after DNS has issued it).
param customDomainName = 'playhoss.app'
param customDomainCertificateId = readEnvironmentVariable('CUSTOM_DOMAIN_CERTIFICATE_ID', '')

// Feature flags (docs/feature-flags.md): the store prod and dev share, read with no label.
param appConfigLabel = ''

// Uptime and error alerts (docs/runbook.md, docs/deploy.md#uptime-and-error-alerts), emailed to the same owner address
// as the budget; with BUDGET_ALERT_EMAIL unset nothing is created. The 5xx and exception alerts always run. The
// availability test (and so the site-down alert) is OFF unless the repository variable AVAILABILITY_TEST is `true`
// (owner's decision, #278): it hits /health/ready every 5 minutes from 3 US locations, which keeps the app from ever
// scaling to zero (about the cost of MIN_REPLICAS=1, plus the test runs). Turn it on before App Store submission.
param alertsEnabled = true
param alertEmail = readEnvironmentVariable('BUDGET_ALERT_EMAIL', '')
param availabilityTestEnabled = readEnvironmentVariable('AVAILABILITY_TEST', '') == 'true'
param availabilityTestFrequencySeconds = 300
