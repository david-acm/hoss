using '../main.bicep'

// The dev site (.github/workflows/deploy-dev.yml): any branch, deployed by hand, next to production
// in the same subscription and region but in its own resource group with its own resources. Every
// name carries `dev`, and the registry / SQL server suffix comes from the resource group, so nothing
// collides with prod. Sizing is fixed here, not read from the repository variables (those size prod).
param location = readEnvironmentVariable('AZURE_LOCATION', 'eastus2')
param resourceGroupName = 'rg-hoss-dev'
param environmentName = 'dev'
param namePrefix = 'hoss'

param containerImage = readEnvironmentVariable('CONTAINER_IMAGE', '')
param sqlAdminClientId = readEnvironmentVariable('SQL_ADMIN_CLIENT_ID', '')

// Scale to zero and a free-offer database (a subscription may hold 10 of them): dev costs about the
// price of its registry. The free allowance is per database, so dev never eats into prod's.
param minReplicas = 0
param databaseSku = 'FreeServerless'
// Container Apps' default cooldown: the free database pauses 15 minutes after the app has gone, so a
// longer one would spend its monthly allowance (prod waits an hour on an always-on Basic database).
param scaleToZeroAfterSeconds = 300

param monthlyBudgetAmount = 10
param budgetAlertEmail = readEnvironmentVariable('BUDGET_ALERT_EMAIL', '')
param budgetStartDate = readEnvironmentVariable('BUDGET_START_DATE', '')

// The owner's feedback inbox key (repository secret FEEDBACK_INBOX_KEY, set by owner-setup.sh --inbox-key); empty: off.
param feedbackInboxKey = readEnvironmentVariable('FEEDBACK_INBOX_KEY', '')

// Feature flags (docs/feature-flags.md): the store prod and dev share, read with the `dev` label.
param appConfigLabel = 'dev'

// Rate limits (ADR 0012): on by default (prod enforces them); off on dev, which is for trying branches and load runs.
// A `RateLimits` flag with the `dev` label in the store would win over this.
//
// TapAndSee: on here before its release, so the new first game can be tried (docs/first-game.md). Same rule: the store wins.
// TrickHint: on here for the same reason: Guided mode's "why that card won".
param appSettings = {
  FeatureManagement__RateLimits: 'false'
  FeatureManagement__TapAndSee: 'true'
  FeatureManagement__TrickHint: 'true'
}

// Uptime and error alerts: prod only (dev holds whatever branch was deployed last, and its free database must be left
// to pause). main.bicep's default, said here so the choice is visible.
param alertsEnabled = false
