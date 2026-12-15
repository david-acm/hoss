// The one Azure App Configuration store that holds Hoss's feature flags (docs/feature-flags.md), shared by prod and dev:
// the Free tier allows only a few stores per subscription, and one is all Hoss needs. Each environment reads its own
// label (prod: none, dev: `dev`). Both environments' deployments declare the store with the same properties, so either
// may run first; each adds only its own identity's role and its own audit log route.
// Free tier: no SLA, 10 MB, 1,000 requests a day, no private endpoints (so public network access stays on), no purge
// protection or geo-replicas. Access keys are off: every read is Entra, with the app's managed identity.

@description('Azure region of the store.')
param location string

@description('Name of the store (globally unique).')
param name string

@description('Principal ID of the app identity that reads the flags (App Configuration Data Reader).')
param readerPrincipalId string

@description('Short environment name, for the name of this environment\'s audit log route.')
param environmentName string

@description('Log Analytics workspace that receives this environment\'s copy of the store\'s audit log.')
param logAnalyticsWorkspaceId string

// Built-in role: App Configuration Data Reader (data plane, read only).
var dataReaderRoleId = '516239f1-63e1-4d78-a4de-a74fb236a071'

resource store 'Microsoft.AppConfiguration/configurationStores@2024-06-01' = {
  name: name
  location: location
  sku: { name: 'free' }
  properties: {
    disableLocalAuth: true
    // The Free tier has no private endpoints: the store is reached over its public endpoint, with Entra tokens only.
    publicNetworkAccess: 'Enabled'
  }
}

resource reader 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  name: guid(store.id, readerPrincipalId, dataReaderRoleId)
  scope: store
  properties: {
    roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', dataReaderRoleId)
    principalId: readerPrincipalId
    principalType: 'ServicePrincipal'
  }
}

// Who changed which flag when (data-plane writes and control-plane changes; reads are not audited), kept in the
// environment's workspace under its 0.5 GB daily cap.
#disable-next-line use-recent-api-versions // the newest diagnosticSettings version there is
resource audit 'Microsoft.Insights/diagnosticSettings@2021-05-01-preview' = {
  name: 'audit-to-${environmentName}'
  scope: store
  properties: {
    workspaceId: logAnalyticsWorkspaceId
    logs: [
      { category: 'Audit', enabled: true }
    ]
  }
}

output name string = store.name
output endpoint string = store.properties.endpoint
