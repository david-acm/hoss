targetScope = 'subscription'

// Hoss on Azure: one resource group holding everything the app needs.
// Container Apps (the Hoss.Web image) + Azure SQL (Polecat event store + Wolverine outbox),
// a private registry, and a user-assigned identity the app uses for the registry pull, the database login
// and reading the feature flags from the App Configuration store prod and dev share (rg-hoss-shared). No passwords and no Key Vault: every credential is Entra. The one app secret, the
// owner's feedback inbox key, comes from a GitHub Actions secret into a Container Apps secret.
// Deployed by .github/workflows/deploy.yml; see docs/deploy.md.

@description('Azure region for every resource.')
param location string

@description('Resource group to create (or reuse) for this environment.')
param resourceGroupName string

@description('Short environment name used in resource names, e.g. prod.')
@maxLength(8)
param environmentName string

@description('Naming prefix for every resource.')
@maxLength(10)
param namePrefix string = 'hoss'

@description('Image the web app runs, e.g. <registry>/hoss-web:<sha>. Empty skips the container app: the first deploy has no image yet, so the pipeline provisions everything else, builds the image into the new registry, then deploys again with it.')
param containerImage string = ''

@description('Application (client) ID of the identity that deploys this template. It becomes the Microsoft Entra admin of the SQL server so the pipeline can create the app\'s database user.')
param sqlAdminClientId string

@description('Display name recorded for the SQL Entra admin.')
param sqlAdminLogin string = 'hoss-deployer'

@description('Minimum replicas. 0 scales the app to zero once it has had no traffic for scaleToZeroAfterSeconds (the cheapest option), at the price of an app cold start (about 20 s) on the next visit. 1 keeps the app warm, billed at the lower idle rate while it is quiet enough (docs/deploy.md#always-on). With a serverless database, 1 also keeps the database awake (Wolverine polls it): pair a warm app with an always-on DTU databaseSku (Basic, S0-S2).')
@minValue(0)
@maxValue(1)
param minReplicas int = 0

@description('Seconds without traffic before the app scales from its last replica to zero (the Container Apps scale cooldownPeriod; only that last step waits for it). Container Apps defaults to 300. Ignored with minReplicas 1. While the app runs, Wolverine keeps a serverless database online, so a long cooldown spends a free database\'s monthly allowance: pair it with an always-on DTU databaseSku (Basic, S0-S2).')
@minValue(0)
param scaleToZeroAfterSeconds int = 300

@description('''Database SKU.
FreeServerless: the Azure SQL free offer, 100,000 vCore seconds + 32 GB a month, then paused until next month. Costs nothing; fits a short scale-to-zero cooldown, because the database is only online while the app runs plus 15 minutes. Only a NEW database can take the free offer, and one that leaves it can't come back.
Serverless: the same, billed per vCore second with no monthly cap. About $190/month if it never pauses, so only with minReplicas 0 and a short cooldown.
Basic: 5 DTU / 2 GB, always on, about $5/month flat. Never pauses, so it pairs with any minReplicas and cooldown. Moving a free-offer database here takes two updates: the deploy pipeline turns the free limit off first (infra/scripts/leave-free-tier.sh).
S0 / S1 / S2: Standard, 10 / 20 / 50 DTU, 250 GB included, always on, about $15 / $30 / $75 a month. Prod is S0 (minReplicas 1), chosen from the load tests on staging (docs/staging.md).''')
@allowed([ 'FreeServerless', 'Serverless', 'Basic', 'S0', 'S1', 'S2' ])
param databaseSku string = 'FreeServerless'

@description('vCPU of the web app\'s one container, as a string (Bicep has no decimals); its memory is twice that in GiB, the Consumption plan\'s fixed ratio (0.5 -> 1Gi, 1 -> 2Gi, 2 -> 4Gi). 0.5 for prod and dev; staging may measure a bigger one.')
@allowed([ '0.25', '0.5', '0.75', '1', '1.25', '1.5', '1.75', '2' ])
param webCpu string = '0.5'

@description('Daily ingestion cap of the environment\'s Log Analytics workspace (Application Insights writes into it), in GB, as a string (Bicep has no decimals). At the cap ingestion stops until the next UTC day; 0.5 for prod and dev.')
param logDailyQuotaGb string = '0.5'

@description('Read the feature flags from the App Configuration store prod and dev share (rg-hoss-shared). false: no store, no role or audit route on it; the app runs on the flags\' defaults plus any FeatureManagement__<Name> in appSettings (docs/feature-flags.md). Staging: false, so a run leaves nothing behind in the shared group.')
param useSharedAppConfig bool = true

@description('Extra plain (non-secret) app settings for the web container, name -> value, e.g. { FeatureManagement__RateLimits: \'false\' }. Never a secret: these land in the revision\'s template in clear. Empty for prod and dev.')
param appSettings object = {}

@description('Monthly cost budget for the resource group, in the billing currency.')
param monthlyBudgetAmount int = 20

@description('Email notified when spend crosses 80% and 100% of the budget. Empty skips the budget.')
param budgetAlertEmail string = ''

@description('Start date of an existing budget. Azure rejects any change to it after creation, so the pipeline reads it back and passes it in; empty (no budget yet) uses the first of the current month.')
param budgetStartDate string = ''

@description('Key of the owner\'s feedback inbox (/feedback-inbox), from the FEEDBACK_INBOX_KEY repository secret. Empty leaves the inbox off.')
@secure()
param feedbackInboxKey string = ''

@description('Resource group of the one App Configuration store (feature flags) that prod and dev share: the Free tier allows only a few stores per subscription. Both environments declare it with the same properties, so either may deploy first.')
param sharedResourceGroupName string = 'rg-${namePrefix}-shared'

@description('Label this environment reads its feature flags with (docs/feature-flags.md): empty for no label (prod), dev for the dev site.')
param appConfigLabel string = ''

@description('Custom domain the web app answers on (docs/deploy.md#custom-domain), e.g. playhoss.app; empty for none (dev).')
param customDomainName string = ''

@description('Id of the environment\'s issued managed certificate for customDomainName (infra/scripts/custom-domain.sh certificate); empty until the first deploy has issued it, which adds the domain unbound for the deploy to bind.')
param customDomainCertificateId string = ''

@description('Uptime and error alerts (modules/alerts.bicep, docs/runbook.md): an availability test on /health/ready and alert rules for the site being down, /api 5xx answers and a spike of server exceptions, emailed to alertEmail. Off by default; prod turns it on. Nothing is created without an email.')
param alertsEnabled bool = false

@description('Email the alerts go to (prod: the BUDGET_ALERT_EMAIL repository variable). Empty skips the alerts.')
param alertEmail string = ''

@description('''Run the availability test. A request every few minutes is traffic, so while it runs an app with minReplicas 0 never
reaches its scale-to-zero cooldown and is billed at the active rate all month (about $34 more than an idle app); with
minReplicas 1, as in prod, it costs the test runs (billed per run per location). Off (the default; prod turns it on with
AVAILABILITY_TEST=true) keeps the test and its site-down alert but stops both. The 5xx and exception alerts run either way.''')
param availabilityTestEnabled bool = false

@description('Seconds between test runs from each location: 300 (5 min) or 900 (15 min).')
@allowed([ 300, 900 ])
param availabilityTestFrequencySeconds int = 300

@description('Availability test locations (Application Insights location ids); each run is billed per location.')
param availabilityTestLocations array = [
  'us-va-ash-azr' // East US
  'us-tx-sn1-azr' // South Central US
  'us-ca-sjc-azr' // West US
]

@description('Alert when this many test locations fail in the same window (one failing alone is usually the network).')
@minValue(1)
param availabilityFailedLocations int = 2

@description('Alert when more than this many /api requests answer 5xx in 10 minutes. A database failover gives a few 503s; a broken deploy gives many.')
@minValue(0)
param apiFailureThreshold int = 5

@description('Alert when more than this many server exceptions are recorded in 10 minutes.')
@minValue(0)
param exceptionThreshold int = 10

@description('Current month (yyyy-MM). Only a default: utcNow() is allowed nowhere else.')
param currentMonth string = utcNow('yyyy-MM')

resource rg 'Microsoft.Resources/resourceGroups@2025-04-01' = {
  name: resourceGroupName
  location: location
}

// The shared feature-flag store's group (modules/appconfig.bicep, deployed from the workload so the app's role exists
// before the app starts). The store's name is the subscription's, so prod and dev compute the same one.
resource sharedRg 'Microsoft.Resources/resourceGroups@2025-04-01' = if (useSharedAppConfig) {
  name: sharedResourceGroupName
  location: location
}

var appConfigName = 'appcs-${namePrefix}-${take(uniqueString(subscription().id), 6)}'

module workload 'modules/workload.bicep' = {
  scope: rg
  name: 'hoss-workload-${environmentName}'
  params: {
    location: location
    environmentName: environmentName
    namePrefix: namePrefix
    containerImage: containerImage
    sqlAdminClientId: sqlAdminClientId
    sqlAdminLogin: sqlAdminLogin
    minReplicas: minReplicas
    scaleToZeroAfterSeconds: scaleToZeroAfterSeconds
    databaseSku: databaseSku
    monthlyBudgetAmount: monthlyBudgetAmount
    budgetAlertEmail: budgetAlertEmail
    budgetStartDate: empty(budgetStartDate) ? '${currentMonth}-01T00:00:00Z' : budgetStartDate
    feedbackInboxKey: feedbackInboxKey
    appConfigResourceGroupName: sharedRg.name
    useSharedAppConfig: useSharedAppConfig
    appConfigName: appConfigName
    appConfigLabel: appConfigLabel
    customDomainName: customDomainName
    customDomainCertificateId: customDomainCertificateId
    alertsEnabled: alertsEnabled
    alertEmail: alertEmail
    availabilityTestEnabled: availabilityTestEnabled
    availabilityTestFrequencySeconds: availabilityTestFrequencySeconds
    availabilityTestLocations: availabilityTestLocations
    availabilityFailedLocations: availabilityFailedLocations
    apiFailureThreshold: apiFailureThreshold
    exceptionThreshold: exceptionThreshold
    webCpu: webCpu
    logDailyQuotaGb: logDailyQuotaGb
    appSettings: appSettings
  }
}

@description('Name of the container registry (az acr build target).')
output registryName string = workload.outputs.registryName

@description('Login server of the container registry.')
output registryLoginServer string = workload.outputs.registryLoginServer

@description('Name of the SQL logical server.')
output sqlServerName string = workload.outputs.sqlServerName

@description('Fully qualified domain name of the SQL logical server.')
output sqlServerFqdn string = workload.outputs.sqlServerFqdn

@description('Name of the database.')
output databaseName string = workload.outputs.databaseName

@description('Name of the app identity, which is also its database user name.')
output identityName string = workload.outputs.identityName

@description('Client ID of the app identity (its SQL SID).')
output identityClientId string = workload.outputs.identityClientId

@description('Name of the shared App Configuration store (feature flags); empty without it (staging).')
output appConfigName string = workload.outputs.appConfigName

@description('Name of the container app.')
output webAppName string = workload.outputs.webAppName

@description('Public FQDN of the web app (empty until the app exists).')
output webAppFqdn string = workload.outputs.webAppFqdn
