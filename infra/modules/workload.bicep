// Everything in the Hoss resource group. Raw resources rather than AVM modules: the set is
// small, and farkle's history shows AVM defaults (HA on, public access off, ...) are the
// usual source of first-deploy failures.

@description('Azure region for every resource.')
param location string

@description('Short environment name used in resource names, e.g. prod.')
param environmentName string

@description('Naming prefix for every resource.')
param namePrefix string

@description('Image the web app runs. Empty skips the container app (first deploy, before the image exists).')
param containerImage string

@description('Application (client) ID of the deploying identity: the SQL server\'s Microsoft Entra admin.')
param sqlAdminClientId string

@description('Display name recorded for the SQL Entra admin.')
param sqlAdminLogin string

@description('Minimum replicas of the web app (0 = scale to zero).')
param minReplicas int

@description('Seconds without traffic before the last replica is removed (scale cooldownPeriod; see main.bicep).')
param scaleToZeroAfterSeconds int

@description('Database SKU: FreeServerless, Serverless, Basic, S0, S1 or S2 (see main.bicep).')
param databaseSku string

@description('Monthly cost budget for the resource group.')
param monthlyBudgetAmount int

@description('Email notified at 80% and 100% of the budget. Empty skips the budget.')
param budgetAlertEmail string

@description('Budget start date (first of a month), fixed once the budget exists.')
param budgetStartDate string

@description('Key of the owner\'s feedback inbox (/feedback-inbox). Empty leaves the inbox off.')
@secure()
param feedbackInboxKey string = ''

@description('Resource group of the App Configuration store prod and dev share (feature flags).')
param appConfigResourceGroupName string

@description('Read the feature flags from that store; false: no store (staging), the app runs on the flags\' defaults and appSettings.')
param useSharedAppConfig bool = true

@description('Name of that store.')
param appConfigName string

@description('Label this environment reads its feature flags with; empty for no label.')
param appConfigLabel string = ''

@description('Custom domain the web app answers on; empty for none.')
param customDomainName string = ''

@description('Id of the issued managed certificate for customDomainName; empty adds the domain unbound (custom-domain.sh bind issues and binds it).')
param customDomainCertificateId string = ''

@description('Uptime and error alerts (modules/alerts.bicep, docs/runbook.md). Created only when on and alertEmail is set.')
param alertsEnabled bool = false

@description('Email the alerts go to. Empty skips the alerts.')
param alertEmail string = ''

@description('Run the availability test on /health/ready (it keeps a scale-to-zero app warm; see main.bicep).')
param availabilityTestEnabled bool = false

@description('Seconds between availability test runs from each location: 300 or 900.')
param availabilityTestFrequencySeconds int = 300

@description('Availability test locations (Application Insights location ids).')
param availabilityTestLocations array = []

@description('Alert when this many test locations fail together.')
param availabilityFailedLocations int = 2

@description('Alert when more than this many /api requests answer 5xx in 10 minutes.')
param apiFailureThreshold int = 5

@description('Alert when more than this many server exceptions are recorded in 10 minutes.')
param exceptionThreshold int = 10

@description('vCPU of the web container (a string); memory is twice that in GiB (see main.bicep).')
param webCpu string = '0.5'

@description('Daily ingestion cap of the Log Analytics workspace in GB (a string; see main.bicep).')
param logDailyQuotaGb string = '0.5'

@description('Extra plain (non-secret) app settings for the web container, name -> value (see main.bicep).')
param appSettings object = {}

// ---------------------------------------------------------------------------
// Naming: CAF abbreviations, "<abbr>-<prefix>-<env>". Globally unique names (registry,
// SQL server) get a short suffix derived from the resource group.
// ---------------------------------------------------------------------------
var suffix = take(uniqueString(resourceGroup().id), 6)
var identityName = 'id-${namePrefix}-${environmentName}'
var registryName = take('cr${namePrefix}${environmentName}${suffix}', 50)
var sqlServerName = 'sql-${namePrefix}-${environmentName}-${suffix}'
var databaseName = 'sqldb-${namePrefix}'
var webAppName = 'ca-${namePrefix}-web-${environmentName}'
var deployApp = !empty(containerImage)
// appSettings as container env (staging: its feature flags, since it reads no store). Plain values, never secrets.
var extraEnv = [for setting in items(appSettings): { name: setting.key, value: string(setting.value) }]

// The Consumption plan's fixed vCPU:memory ratio (1:2), for each vCPU main.bicep allows.
var webMemory = {
  '0.25': '0.5Gi'
  '0.5': '1Gi'
  '0.75': '1.5Gi'
  '1': '2Gi'
  '1.25': '2.5Gi'
  '1.5': '3Gi'
  '1.75': '3.5Gi'
  '2': '4Gi'
}

// Built-in role: AcrPull.
var acrPullRoleId = '7f951dda-4ed3-4680-a7ca-43fe172d538d'

// ---------------------------------------------------------------------------
// Identity: the app's single credential. Pulls the image, and logs in to SQL as a
// contained database user created by the pipeline (docs/deploy.md).
// ---------------------------------------------------------------------------
resource identity 'Microsoft.ManagedIdentity/userAssignedIdentities@2024-11-30' = {
  name: identityName
  location: location
}

// ---------------------------------------------------------------------------
// Logs. Capped (prod and dev: 0.5 GB a day) so a log storm cannot run up the bill.
// ---------------------------------------------------------------------------
resource logAnalytics 'Microsoft.OperationalInsights/workspaces@2025-02-01' = {
  name: 'log-${namePrefix}-${environmentName}'
  location: location
  properties: {
    sku: { name: 'PerGB2018' }
    retentionInDays: 30
    workspaceCapping: { dailyQuotaGb: json(logDailyQuotaGb) }
  }
}

// ---------------------------------------------------------------------------
// Application Insights, workspace-based: its telemetry lands in the workspace above, so the
// 0.5 GB daily cap covers it too. The app turns OpenTelemetry on only when it gets the
// connection string (docs/telemetry.md); traces are rate-limited in the app (5 a second).
// Each environment has its own workspace and so its own cap: a staging load run never eats prod's.
// ---------------------------------------------------------------------------
resource appInsights 'Microsoft.Insights/components@2020-02-02' = {
  name: 'appi-${namePrefix}-${environmentName}'
  location: location
  kind: 'web'
  properties: {
    Application_Type: 'web'
    WorkspaceResourceId: logAnalytics.id
    IngestionMode: 'LogAnalytics'
    RetentionInDays: 30
  }
}

// ---------------------------------------------------------------------------
// The 90-day launch scorecard (#310, docs/telemetry.md#launch-scorecard) reads AppEvents (the game milestone and usage
// customEvents) back to launch day, so that table alone keeps 90 days. Application Insights tables keep up to 90 days at
// no charge, so this adds nothing to the bill; the others are set to 30 below. The table's schema is the platform's: only
// its plan and retention are set here.
// ---------------------------------------------------------------------------
resource appEventsRetention 'Microsoft.OperationalInsights/workspaces/tables@2025-02-01' = {
  parent: logAnalytics
  name: 'AppEvents'
  properties: {
    plan: 'Analytics'
    retentionInDays: 90
    totalRetentionInDays: 90
  }
  dependsOn: [ appInsights ]
}

// ---------------------------------------------------------------------------
// The other Application Insights tables: 30 days, as the privacy policy says (Privacy.razor, docs/privacy-inventory.md).
// Azure keeps each of these 90 days whatever the workspace's own retention is, so each is set by name. The list is
// Microsoft's (tests/scripts/telemetry-queries.test.sh links it and checks this one): a table it gains later goes here too.
// totalRetentionInDays as well, or the rows older than 30 days would stay in long-term retention.
// ---------------------------------------------------------------------------
var diagnosticsTables = [
  'AppAvailabilityResults'
  'AppBrowserTimings'
  'AppDependencies'
  'AppExceptions'
  'AppGenAIContent'
  'AppMetrics'
  'AppPageViews'
  'AppPerformanceCounters'
  'AppRequests'
  'AppSystemEvents'
  'AppTraces'
]

// One at a time: they all change the same workspace.
@batchSize(1)
resource diagnosticsRetention 'Microsoft.OperationalInsights/workspaces/tables@2025-02-01' = [for table in diagnosticsTables: {
  parent: logAnalytics
  name: table
  properties: {
    plan: 'Analytics'
    retentionInDays: 30
    totalRetentionInDays: 30
  }
  dependsOn: [ appEventsRetention ]
}]

// ---------------------------------------------------------------------------
// The telemetry dashboard (Azure Monitor dashboards with Grafana: free, preview), its panels the saved queries of
// docs/telemetry/*.kql; shown under the Application Insights resource (docs/telemetry.md#the-dashboard).
// ---------------------------------------------------------------------------
module telemetryDashboard 'telemetry-dashboard.bicep' = {
  name: 'telemetry-dashboard'
  params: {
    name: 'dash-${namePrefix}-${environmentName}'
    location: location
    appInsightsId: appInsights.id
  }
}

// ---------------------------------------------------------------------------
// Registry: Basic, admin user off. The app pulls with its identity (AcrPull); the
// pipeline builds with `az acr build` (no docker login, no runner Docker daemon).
// ---------------------------------------------------------------------------
resource registry 'Microsoft.ContainerRegistry/registries@2025-04-01' = {
  name: registryName
  location: location
  sku: { name: 'Basic' }
  properties: {
    adminUserEnabled: false
    anonymousPullEnabled: false
    publicNetworkAccess: 'Enabled'
  }
}

resource identityAcrPull 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  name: guid(registry.id, identity.id, acrPullRoleId)
  scope: registry
  properties: {
    roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', acrPullRoleId)
    principalId: identity.properties.principalId
    principalType: 'ServicePrincipal'
  }
}

// ---------------------------------------------------------------------------
// Feature flags (docs/feature-flags.md): the shared App Configuration store, read by this identity
// (App Configuration Data Reader), its audit log routed to this environment's workspace.
// ---------------------------------------------------------------------------
module appConfig 'appconfig.bicep' = if (useSharedAppConfig) {
  name: 'hoss-appconfig-${environmentName}'
  scope: resourceGroup(appConfigResourceGroupName)
  params: {
    location: location
    name: appConfigName
    readerPrincipalId: identity.properties.principalId
    environmentName: environmentName
    logAnalyticsWorkspaceId: logAnalytics.id
  }
}

// ---------------------------------------------------------------------------
// Azure SQL: Entra-only auth (no SQL logins, no password anywhere). The deploying
// identity is the Entra admin, so the pipeline can create the app's database user.
// ---------------------------------------------------------------------------
resource sqlServer 'Microsoft.Sql/servers@2025-01-01' = {
  name: sqlServerName
  location: location
  properties: {
    minimalTlsVersion: '1.2'
    publicNetworkAccess: 'Enabled'
    administrators: {
      administratorType: 'ActiveDirectory'
      azureADOnlyAuthentication: true
      principalType: 'Application'
      login: sqlAdminLogin
      // For an application, SQL keys the principal on its application (client) ID.
      sid: sqlAdminClientId
      tenantId: tenant().tenantId
    }
  }
}

// The special 0.0.0.0 rule: "allow Azure services", which covers the Container Apps egress.
// The pipeline adds (and removes) its own runner IP while it creates the database user.
resource sqlAllowAzure 'Microsoft.Sql/servers/firewallRules@2025-01-01' = {
  parent: sqlServer
  name: 'AllowAllWindowsAzureIps'
  properties: {
    startIpAddress: '0.0.0.0'
    endIpAddress: '0.0.0.0'
  }
}

// FreeServerless / Serverless: General Purpose serverless, 0.5-1 vCore, auto-pause after
// 15 idle minutes (the minimum, and fixed for the free offer). Basic: 5 DTU, always on, 2 GB.
// S0 / S1 / S2: Standard, 10 / 20 / 50 DTU, always on, 250 GB included (staging's candidate sizes).
// The Basic branch sends no serverless or free-offer property (minCapacity, autoPauseDelay, useFreeLimit,
// freeLimitExhaustionBehavior): none applies to a DTU database. A free-offer database can't change tier in
// the same update that leaves the offer, so the pipeline turns its free limit off in a separate update just
// before this deploy (infra/scripts/leave-free-tier.sh); this PUT then scales a paid serverless database
// to Basic in place: same server, same name, same data.
var isServerless = databaseSku == 'FreeServerless' || databaseSku == 'Serverless'
var isFree = databaseSku == 'FreeServerless'
// The DTU SKUs: the database's sku and its maximum size (Basic's 2 GB is also its ceiling; Standard includes 250 GB).
var dtuSkus = {
  Basic: { sku: { name: 'Basic', tier: 'Basic', capacity: 5 }, maxSizeBytes: 2147483648 }
  S0: { sku: { name: 'S0', tier: 'Standard', capacity: 10 }, maxSizeBytes: 268435456000 }
  S1: { sku: { name: 'S1', tier: 'Standard', capacity: 20 }, maxSizeBytes: 268435456000 }
  S2: { sku: { name: 'S2', tier: 'Standard', capacity: 50 }, maxSizeBytes: 268435456000 }
}

resource database 'Microsoft.Sql/servers/databases@2025-01-01' = {
  parent: sqlServer
  name: databaseName
  location: location
  sku: isServerless
    ? { name: 'GP_S_Gen5_1', tier: 'GeneralPurpose', family: 'Gen5', capacity: 1 }
    : dtuSkus[databaseSku].sku
  properties: union(
    {
      zoneRedundant: false
      requestedBackupStorageRedundancy: 'Local'
      maxSizeBytes: isServerless ? 34359738368 : dtuSkus[databaseSku].maxSizeBytes // 32 GB (free-offer ceiling) / the DTU SKU's
    },
    isServerless
      ? {
          minCapacity: json('0.5')
          useFreeLimit: isFree
        }
      : {},
    // The free offer rejects any auto-pause delay but its default (60 min); paid serverless pauses after 15.
    isServerless && !isFree ? { autoPauseDelay: 15 } : {},
    // At the monthly free limit, pause until next month rather than start billing.
    isFree ? { freeLimitExhaustionBehavior: 'AutoPause' } : {}
  )
}

// ---------------------------------------------------------------------------
// Container Apps environment (consumption only).
// ---------------------------------------------------------------------------
resource containerEnv 'Microsoft.App/managedEnvironments@2025-01-01' = {
  name: 'cae-${namePrefix}-${environmentName}'
  location: location
  properties: {
    zoneRedundant: false
    appLogsConfiguration: {
      destination: 'log-analytics'
      logAnalyticsConfiguration: {
        customerId: logAnalytics.properties.customerId
        sharedKey: logAnalytics.listKeys().primarySharedKey
      }
    }
  }
}

// Passwordless: SqlClient fetches a token for the user-assigned identity (needs the
// Microsoft.Data.SqlClient.Extensions.Azure package in SqlClient 7). The connect timeout
// alone does not ride out a serverless resume: a paused database refuses the first login at
// once (error 40613), so it is the connect retries that wait. The app adds about a minute of
// them (ConnectRetryCount=6, ConnectRetryInterval=10) in src/Hoss/ServerlessResume.cs unless
// this string sets its own; keep 90 s so those retries fit inside one connect.
var connectionString = 'Server=tcp:${sqlServer.properties.fullyQualifiedDomainName},1433;Database=${databaseName};Authentication=Active Directory Managed Identity;User Id=${identity.properties.clientId};Encrypt=True;TrustServerCertificate=False;Connect Timeout=90'

resource webApp 'Microsoft.App/containerApps@2025-01-01' = if (deployApp) {
  name: webAppName
  location: location
  identity: {
    type: 'UserAssigned'
    userAssignedIdentities: { '${identity.id}': {} }
  }
  properties: {
    managedEnvironmentId: containerEnv.id
    configuration: {
      activeRevisionsMode: 'Single'
      ingress: {
        external: true
        targetPort: 8080
        // 'auto' negotiates HTTP/1.1 upgrades, so SignalR WebSockets work.
        transport: 'auto'
        // SignalR state is in memory: keep a client on the replica that holds its connection.
        stickySessions: { affinity: 'sticky' }
        // The custom domain (docs/deploy.md#custom-domain). Declared here so a Bicep deploy keeps it: bound to its managed
        // certificate once the deploy has issued one, and until then added unbound, which is what lets Azure issue it.
        customDomains: empty(customDomainName) ? [] : [
          empty(customDomainCertificateId) ? {
            name: customDomainName
            bindingType: 'Disabled'
          } : {
            name: customDomainName
            bindingType: 'SniEnabled'
            certificateId: customDomainCertificateId
          }
        ]
      }
      registries: [
        {
          server: registry.properties.loginServer
          identity: identity.id
        }
      ]
      // Carries the ingestion key: kept out of the plain env list and the revision's template. The feedback inbox's
      // key joins it only when one is set (a Container Apps secret can't be empty); without it the inbox stays off.
      secrets: concat([
        { name: 'appinsights-connection-string', value: appInsights.properties.ConnectionString }
      ], empty(feedbackInboxKey) ? [] : [
        { name: 'feedback-inbox-key', value: feedbackInboxKey }
      ])
    }
    template: {
      containers: [
        {
          name: 'web'
          image: containerImage
          resources: { cpu: json(webCpu), memory: webMemory[webCpu] }
          env: concat([
            { name: 'ASPNETCORE_ENVIRONMENT', value: 'Production' }
            { name: 'ASPNETCORE_HTTP_PORTS', value: '8080' }
            // Not a secret: it names the server and the identity, and holds no credential.
            { name: 'ConnectionStrings__Hoss', value: connectionString }
            // DefaultAzureCredential (if the app ever uses it) picks this identity.
            { name: 'AZURE_CLIENT_ID', value: identity.properties.clientId }
            // Where the pages, which run in the app, call its API and game hub: the app's own Container Apps address, always
            // there whatever the custom domain. Through the ingress, not localhost: the ingress counts requests before it
            // scales the app to zero, and an open page may make no other. StayAwake asks here for a quiet table too.
            { name: 'Api__Address', value: 'https://${webAppName}.${containerEnv.properties.defaultDomain}/' }
            // Switches on OpenTelemetry -> Application Insights (absent: no exporter).
            { name: 'APPLICATIONINSIGHTS_CONNECTION_STRING', secretRef: 'appinsights-connection-string' }
          ], !useSharedAppConfig ? [] : [
            // The feature flags' store (not a secret: an endpoint, read with this identity; docs/feature-flags.md). Naming
            // the module's output also makes the app wait for the identity's reader role.
            { name: 'AppConfiguration__Endpoint', value: appConfig!.outputs.endpoint }
          ], !useSharedAppConfig || empty(appConfigLabel) ? [] : [
            { name: 'AppConfiguration__Label', value: appConfigLabel }
          ], empty(feedbackInboxKey) ? [] : [
            // Opens the owner's feedback inbox (docs/deploy.md); the app treats a key under 32 characters as none.
            { name: 'Feedback__InboxKey', secretRef: 'feedback-inbox-key' }
          ], extraEnv)
          // HTTP probes on the app's health endpoints (src/Hoss.Web/Health.cs). Only readiness touches
          // SQL: a serverless database resuming (30-60 s) takes the replica out of rotation but never
          // restarts it. Probes run only while a replica runs, and Wolverine already keeps the database
          // awake then, so they don't stop it auto-pausing once the app has scaled to zero.
          probes: [
            {
              // The app listens only after its schema is applied (a resuming database): up to 3 minutes.
              type: 'Startup'
              httpGet: { path: '/health/live', port: 8080 }
              periodSeconds: 5
              timeoutSeconds: 5
              failureThreshold: 36
            }
            {
              type: 'Liveness'
              httpGet: { path: '/health/live', port: 8080 }
              periodSeconds: 30
              timeoutSeconds: 5
              failureThreshold: 3
            }
            {
              type: 'Readiness'
              httpGet: { path: '/health/ready', port: 8080 }
              periodSeconds: 15
              timeoutSeconds: 10
              failureThreshold: 3
              successThreshold: 1
            }
          ]
        }
      ]
      scale: {
        minReplicas: minReplicas
        // How long the app waits without traffic before it goes from its last replica to zero (Container Apps
        // default 300 s; it applies only to that last step). Needs Microsoft.App 2025-01-01 or later.
        cooldownPeriod: scaleToZeroAfterSeconds
        // One replica: SignalR has no backplane, so every player of a game must share it.
        maxReplicas: 1
      }
    }
  }
  dependsOn: [
    identityAcrPull // the first revision pulls the image straight away
  ]
}

// ---------------------------------------------------------------------------
// Uptime and error alerts, emailed to the owner (docs/runbook.md, docs/deploy.md#uptime-and-error-alerts).
// ---------------------------------------------------------------------------
module alerts 'alerts.bicep' = if (alertsEnabled && !empty(alertEmail)) {
  name: 'hoss-alerts-${environmentName}'
  params: {
    location: location
    environmentName: environmentName
    namePrefix: namePrefix
    appInsightsId: appInsights.id
    alertEmail: alertEmail
    webAppFqdn: deployApp ? webApp!.properties.configuration.ingress.fqdn : ''
    availabilityTestEnabled: availabilityTestEnabled
    availabilityTestFrequencySeconds: availabilityTestFrequencySeconds
    availabilityTestLocations: availabilityTestLocations
    availabilityFailedLocations: availabilityFailedLocations
    apiFailureThreshold: apiFailureThreshold
    exceptionThreshold: exceptionThreshold
  }
}

// ---------------------------------------------------------------------------
// Cost guard: email at 80% and 100% of the monthly budget.
// ---------------------------------------------------------------------------
resource budget 'Microsoft.Consumption/budgets@2026-06-01' = if (!empty(budgetAlertEmail)) {
  name: '${namePrefix}-budget-${environmentName}'
  properties: {
    category: 'Cost'
    amount: monthlyBudgetAmount
    timeGrain: 'Monthly'
    timePeriod: { startDate: budgetStartDate }
    notifications: {
      actual80: {
        enabled: true
        operator: 'GreaterThanOrEqualTo'
        threshold: 80
        thresholdType: 'Actual'
        contactEmails: [ budgetAlertEmail ]
      }
      actual100: {
        enabled: true
        operator: 'GreaterThanOrEqualTo'
        threshold: 100
        thresholdType: 'Actual'
        contactEmails: [ budgetAlertEmail ]
      }
    }
  }
}

output registryName string = registry.name
output registryLoginServer string = registry.properties.loginServer
output sqlServerName string = sqlServer.name
output sqlServerFqdn string = sqlServer.properties.fullyQualifiedDomainName
output databaseName string = database.name
output identityName string = identity.name
output identityClientId string = identity.properties.clientId
output appInsightsName string = appInsights.name
output appConfigName string = useSharedAppConfig ? appConfig!.outputs.name : ''
output webAppName string = webAppName
output webAppFqdn string = deployApp ? webApp!.properties.configuration.ingress.fqdn : ''
