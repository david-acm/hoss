using '../main.bicep'

// Staging: a short-lived copy of prod's shape for the load tests (docs/staging.md, issue #99). Created by
// .github/workflows/load-test.yml for one run and deleted with its resource group when the run ends, so no state, no
// custom domain and nothing outside rg-hoss-staging. Same subscription and region as prod; every name carries `staging`
// and the registry / SQL server suffix comes from the resource group, so nothing collides with prod or dev. Sizing is
// fixed here (the repository variables MIN_REPLICAS / DATABASE_SKU size prod only), except the run's `size` input.
param location = readEnvironmentVariable('AZURE_LOCATION', 'eastus2')
param resourceGroupName = 'rg-hoss-staging'
param environmentName = 'staging'
param namePrefix = 'hoss'

param containerImage = readEnvironmentVariable('CONTAINER_IMAGE', '')
param sqlAdminClientId = readEnvironmentVariable('SQL_ADMIN_CLIENT_ID', '')

// The run's `size` input (HOSS_SIZE, set by deploy-azure.yml): prod's shape by default, or a candidate launch size to
// measure against it. Only staging reads it. An unset variable arrives as an empty string, hence the empty() fallback.
var sizeInput = readEnvironmentVariable('HOSS_SIZE', '')
var size = empty(sizeInput) ? 'prod-shape' : sizeInput
var sizes = {
  // Prod today (infra/env/prod.bicepparam + workload.bicep): Basic 5 DTU, one 0.5 vCPU / 1 GiB replica.
  'prod-shape': { databaseSku: 'Basic', webCpu: '0.5' }
  s0: { databaseSku: 'S0', webCpu: '0.5' }
  s1: { databaseSku: 'S1', webCpu: '0.5' }
  s2: { databaseSku: 'S2', webCpu: '0.5' }
  'bigger-cpu': { databaseSku: 'Basic', webCpu: '1' }
  's1-bigger-cpu': { databaseSku: 'S1', webCpu: '1' }
}
param databaseSku = sizes[size].databaseSku
param webCpu = sizes[size].webCpu

// Prod scales to zero after an hour; a run lasts less than that, so it would never scale down mid-run either. 1 keeps
// the one replica warm from the deploy to the delete, so a pause between the readiness check and the first table (or a
// quiet minute in a ramp) can never add a cold start to the numbers. The same replica, so nothing else differs; the
// resource group lives an hour or two, so the warm replica costs cents. maxReplicas stays 1 (no SignalR backplane).
param minReplicas = 1
param scaleToZeroAfterSeconds = 3600

// Its own Log Analytics workspace + Application Insights (every environment has its own), so a run never reaches prod's
// 0.5 GB daily cap or its telemetry. 2 GB: a run's request, dependency and log telemetry, unsampled logs included, stays
// well inside it, and if a run does go past it only that run's own telemetry stops (the client-side numbers in the
// artifact don't depend on it). At about $2.30/GB it bounds a run's ingestion at about $5. The workspace goes with the
// resource group; the workflow saves the run's saved queries into the artifact first.
param logDailyQuotaGb = '2'

// No budget in the resource group: it would be deleted with the group before Azure reports the run's cost. The owner's
// staging budget lives on the subscription, filtered to rg-hoss-staging (owner-setup.sh --staging), and so outlives runs.
param budgetAlertEmail = ''

// No feature-flag store: the shared App Configuration store (rg-hoss-shared) would get a role assignment and an audit
// route to this workspace on every run, left dangling once the group is deleted. Without it the app runs on the flags'
// defaults (HossFeatures: shipped features on, new ones off), and these settings set the ones a load run must pin.
// Mirror any flag prod has switched on that changes server work, e.g. HardBot (CPU-heavy bots).
param useSharedAppConfig = false
param appSettings = {
  // Rate limits (ADR 0012): on by default (prod enforces them); off here, so they log but never refuse the load (#99).
  FeatureManagement__RateLimits: 'false'
}

// Alerts and the availability test: prod only. main.bicep's default, said here so the choice is visible.
param alertsEnabled = false
