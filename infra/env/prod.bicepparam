using '../main.bicep'

// Values the pipeline supplies come from environment variables (set in
// .github/workflows/deploy.yml from repository variables); the rest are fixed here.
param location = readEnvironmentVariable('AZURE_LOCATION', 'eastus2')
param resourceGroupName = readEnvironmentVariable('AZURE_RESOURCE_GROUP', 'rg-hoss-prod')
param environmentName = 'prod'
param namePrefix = 'hoss'

param containerImage = readEnvironmentVariable('CONTAINER_IMAGE', '')
param sqlAdminClientId = readEnvironmentVariable('SQL_ADMIN_CLIENT_ID', '')

// 1 = always on: nobody meets a cold start, and the quiet minutes are billed at Azure's idle rate, which a minimum of 0
// never gets (docs/deploy.md#always-on). 0 = scale to zero once the app has had no traffic for scaleToZeroAfterSeconds
// (an hour; unused with 1), then a cold start of about 20 s; MIN_REPLICAS=0 is the way back. Only with a database that
// never pauses, such as S0 (Standard, 10 DTU, about $15/month). S0 over Basic: the staging load test of 2026-12-22 (wiki
// "Load test summary") saturated S0 at about 25 tables; Basic is good for about 10 (docs/table-limits.md).
// The repository variables override both (docs/deploy.md); an unset variable arrives as an empty string, hence
// the empty() fallbacks rather than readEnvironmentVariable's own.
var minReplicasOverride = readEnvironmentVariable('MIN_REPLICAS', '')
var databaseSkuOverride = readEnvironmentVariable('DATABASE_SKU', '')
param minReplicas = empty(minReplicasOverride) ? 1 : int(minReplicasOverride)
param databaseSku = empty(databaseSkuOverride) ? 'S0' : databaseSkuOverride
param scaleToZeroAfterSeconds = 3600

// $30 is below what a month costs with the app always on, about $37 to $54 (docs/deploy.md#always-on), so its 80% and 100%
// emails come every month.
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
// (owner's decision, #278): it hits /health/ready every 5 minutes from 3 US locations; the app is always on
// anyway, so it costs the test runs (docs/deploy.md#uptime-and-error-alerts). Turn it on before App Store submission.
param alertsEnabled = true
param alertEmail = readEnvironmentVariable('BUDGET_ALERT_EMAIL', '')
param availabilityTestEnabled = readEnvironmentVariable('AVAILABILITY_TEST', '') == 'true'
param availabilityTestFrequencySeconds = 300
