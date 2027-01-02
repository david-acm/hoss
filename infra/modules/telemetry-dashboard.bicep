// The Hoss telemetry dashboard: an "Azure Monitor dashboards with Grafana" dashboard (free, preview; not Azure Managed
// Grafana), kept as code. Every panel runs one saved query from docs/telemetry/*.kql, loaded here with loadTextContent
// so the dashboard and docs/telemetry.md (which shows the same files) cannot drift; tests/scripts/telemetry-queries.test.sh
// checks both. The GrafanaDashboardResourceType tag lists it under the Application Insights resource's
// "Dashboards with Grafana". Viewers need Reader on the dashboard and Monitoring Reader on the Application Insights
// resource (docs/telemetry.md#the-dashboard).

@description('Dashboard resource name, unique in the resource group.')
param name string

@description('Region of the dashboard resource.')
param location string

@description('Resource id of the Application Insights component the panels query.')
param appInsightsId string

// One panel per saved query: title, query file, visualization, place on a 24-column grid.
var panels = [
  { title: 'Game funnel (with and without bots, 30 days)', query: loadTextContent('../../docs/telemetry/game-funnel.kql'), type: 'table', x: 0, y: 0, w: 24, h: 6 }
  { title: 'Where unfinished games stop (30 days)', query: loadTextContent('../../docs/telemetry/where-games-stop.kql'), type: 'barchart', x: 0, y: 6, w: 12, h: 9 }
  { title: 'Learn to play: visits per step (30 days)', query: loadTextContent('../../docs/telemetry/learn-funnel.kql'), type: 'barchart', x: 12, y: 6, w: 12, h: 9 }
  { title: 'Rejected commands by rule (7 days)', query: loadTextContent('../../docs/telemetry/rejections.kql'), type: 'barchart', x: 0, y: 15, w: 12, h: 9 }
  { title: 'Feature flags seen (visits, 30 days)', query: loadTextContent('../../docs/telemetry/flags-seen.kql'), type: 'table', x: 12, y: 15, w: 12, h: 9 }
  { title: 'Games created and won per day', query: loadTextContent('../../docs/telemetry/games-per-day.kql'), type: 'table', x: 0, y: 24, w: 12, h: 8 }
  { title: 'Feedback by category per day', query: loadTextContent('../../docs/telemetry/feedback-per-day.kql'), type: 'table', x: 12, y: 24, w: 12, h: 8 }
  { title: 'A note\'s game: timeline around it (set "Feedback id")', query: loadTextContent('../../docs/telemetry/note-to-game.kql'), type: 'table', x: 0, y: 32, w: 24, h: 10 }
  { title: 'A game\'s notes (set "Game code")', query: loadTextContent('../../docs/telemetry/game-to-notes.kql'), type: 'table', x: 0, y: 42, w: 24, h: 6 }
  { title: 'Server errors (24 h)', query: loadTextContent('../../docs/telemetry/request-failures.kql'), type: 'table', x: 0, y: 48, w: 12, h: 8 }
  { title: 'Slow requests (24 h)', query: loadTextContent('../../docs/telemetry/slow-requests.kql'), type: 'table', x: 12, y: 48, w: 12, h: 8 }
  { title: 'Ways in: how visits started playing (30 days)', query: loadTextContent('../../docs/telemetry/ways-in.kql'), type: 'table', x: 0, y: 56, w: 24, h: 9 }
  { title: 'Optional tips: sheet opened and thanked (30 days)', query: loadTextContent('../../docs/telemetry/tip-funnel.kql'), type: 'barchart', x: 0, y: 65, w: 12, h: 8 }
  { title: 'Turn duration by stage: human vs. bot (14 days)', query: loadTextContent('../../docs/telemetry/turn-duration.kql'), type: 'table', x: 12, y: 65, w: 12, h: 8 }
  { title: 'Play-stage turn duration by trick, lead and forced (14 days)', query: loadTextContent('../../docs/telemetry/turn-duration-play.kql'), type: 'table', x: 0, y: 73, w: 24, h: 8 }
  { title: 'Load test: connections per minute (6 h)', query: loadTextContent('../../docs/telemetry/load-connections.kql'), type: 'table', x: 0, y: 81, w: 12, h: 8 }
  { title: 'Load test: bot queue wait and lateness (6 h)', query: loadTextContent('../../docs/telemetry/load-bots.kql'), type: 'table', x: 12, y: 81, w: 12, h: 8 }
  { title: 'Visits and devices per day (30 days)', query: loadTextContent('../../docs/telemetry/visits-per-day.kql'), type: 'table', x: 0, y: 89, w: 24, h: 8 }
  { title: 'Play with your family: tables opened, joined, played (30 days)', query: loadTextContent('../../docs/telemetry/family-invite.kql'), type: 'table', x: 0, y: 97, w: 24, h: 8 }
  { title: 'Launch scorecard: the day-90 numbers by launch week (UTC, from the 1.0 release)', query: loadTextContent('../../docs/telemetry/launch-scorecard.kql'), type: 'table', x: 0, y: 105, w: 24, h: 10 }
  { title: 'Bots against people: how often a side with a person beats two bots (from the 1.0 release)', query: loadTextContent('../../docs/telemetry/bots-against-people.kql'), type: 'table', x: 0, y: 115, w: 24, h: 8 }
]

var datasource = { type: 'grafana-azure-monitor-datasource', uid: '\${ds}' }

var grafanaPanels = [for (panel, i) in panels: {
  id: i + 1
  title: panel.title
  type: panel.type
  datasource: datasource
  gridPos: { x: panel.x, y: panel.y, w: panel.w, h: panel.h }
  targets: [
    {
      refId: 'A'
      datasource: datasource
      queryType: 'Azure Log Analytics'
      azureLogAnalytics: {
        query: panel.query
        resources: [ appInsightsId ]
        resultFormat: 'table'
        // The saved queries carry their own time window (ago(...)), as they do in the Logs blade.
        dashboardTime: false
      }
    }
  ]
}]

var definition = {
  title: 'Hoss telemetry'
  uid: 'hoss-telemetry'
  editable: true
  schemaVersion: 39
  time: { from: 'now-30d', to: 'now' }
  refresh: ''
  tags: [ 'hoss' ]
  templating: {
    list: [
      { name: 'ds', label: 'Data source', type: 'datasource', query: 'grafana-azure-monitor-datasource', hide: 2 }
      { name: 'feedbackId', label: 'Feedback id', type: 'textbox', query: '', current: { text: '', value: '' } }
      { name: 'gameCode', label: 'Game code', type: 'textbox', query: '', current: { text: '', value: '' } }
    ]
  }
  panels: grafanaPanels
}

resource dashboard 'Microsoft.Dashboard/dashboards@2025-09-01-preview' = {
  name: name
  location: location
  tags: {
    GrafanaDashboardResourceType: 'microsoft.insights/components'
  }
  properties: {}
}

resource dashboardDefinition 'Microsoft.Dashboard/dashboards/dashboardDefinitions@2025-09-01-preview' = {
  parent: dashboard
  name: 'default'
  properties: {
    serializedData: string(definition)
  }
}

output dashboardId string = dashboard.id
