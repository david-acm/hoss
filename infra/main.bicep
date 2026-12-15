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

@description('Minimum replicas. 0 scales the app to zero once it has had no traffic for scaleToZeroAfterSeconds (the cheapest option), at the price of an app cold start (about 20 s) on the next visit. 1 keeps the app warm. With a serverless database, 1 also keeps the database awake (Wolverine polls it): pair a warm app with databaseSku Basic.')
@minValue(0)
@maxValue(1)
param minReplicas int = 0

@description('Seconds without traffic before the app scales from its last replica to zero (the Container Apps scale cooldownPeriod; only that last step waits for it). Container Apps defaults to 300. Ignored with minReplicas 1. While the app runs, Wolverine keeps a serverless database online, so a long cooldown spends a free database\'s monthly allowance: pair it with databaseSku Basic.')
@minValue(0)
param scaleToZeroAfterSeconds int = 300

@description('''Database SKU.
FreeServerless: the Azure SQL free offer, 100,000 vCore seconds + 32 GB a month, then paused until next month. Costs nothing; fits a short scale-to-zero cooldown, because the database is only online while the app runs plus 15 minutes. Only a NEW database can take the free offer, and one that leaves it can't come back.
Serverless: the same, billed per vCore second with no monthly cap. About $190/month if it never pauses, so only with minReplicas 0 and a short cooldown.
Basic: 5 DTU / 2 GB, always on, about $5/month flat. Never pauses, so it pairs with any minReplicas and cooldown (prod: minReplicas 0, an hour's cooldown). Moving a free-offer database here takes two updates: the deploy pipeline turns the free limit off first (infra/scripts/leave-free-tier.sh).''')
@allowed([ 'FreeServerless', 'Serverless', 'Basic' ])
param databaseSku string = 'FreeServerless'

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

@description('Current month (yyyy-MM). Only a default: utcNow() is allowed nowhere else.')
param currentMonth string = utcNow('yyyy-MM')

resource rg 'Microsoft.Resources/resourceGroups@2025-04-01' = {
  name: resourceGroupName
  location: location
}

// The shared feature-flag store's group (modules/appconfig.bicep, deployed from the workload so the app's role exists
// before the app starts). The store's name is the subscription's, so prod and dev compute the same one.
resource sharedRg 'Microsoft.Resources/resourceGroups@2025-04-01' = {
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
    appConfigName: appConfigName
    appConfigLabel: appConfigLabel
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

@description('Name of the shared App Configuration store (feature flags).')
output appConfigName string = workload.outputs.appConfigName

@description('Name of the container app.')
output webAppName string = workload.outputs.webAppName

@description('Public FQDN of the web app (empty until the app exists).')
output webAppFqdn string = workload.outputs.webAppFqdn
