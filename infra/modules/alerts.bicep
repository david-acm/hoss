// Uptime and error alerts (docs/runbook.md): an Application Insights standard availability test on /health/ready, and
// three alert rules routed to one action group that emails the owner. Deployed only for prod, and only when an email
// is set (main.bicep's alertsEnabled + alertEmail): an alert nobody receives is noise.
//
// Scale to zero: prod scales to zero after an hour without traffic. A test every 5 or 15 minutes is traffic, so while
// the test is enabled the app never scales to zero; it costs about what MIN_REPLICAS=1 does, plus the test runs
// themselves (docs/deploy.md#uptime-and-error-alerts). availabilityTestEnabled = false (prod's default until the
// repository variable AVAILABILITY_TEST is true) keeps the resources but stops the test and its site-down alert, and the
// app keeps scaling to zero; the 5xx and exception alerts run either way.

@description('Region of the availability test (alert rules and the action group are global).')
param location string

@description('Short environment name used in resource names, e.g. prod.')
param environmentName string

@description('Naming prefix for every resource.')
param namePrefix string

@description('Resource id of the Application Insights component the test reports to and the log alerts query.')
param appInsightsId string

@description('Email the action group notifies. Never hard-coded: from the BUDGET_ALERT_EMAIL repository variable.')
param alertEmail string

@description('Public FQDN of the web app; empty (no app yet, the first deploy) skips the availability test and its alert.')
param webAppFqdn string

@description('Run the availability test. Off keeps the test resource but stops it (no runs, no cost) and disables its alert.')
param availabilityTestEnabled bool

@description('Seconds between runs from each location: 300 or 900 (the metric alert\'s window follows it).')
@allowed([ 300, 900 ])
param availabilityTestFrequencySeconds int

@description('Test locations (Application Insights location ids). Each run is billed per location.')
param availabilityTestLocations array

@description('Alert when this many locations fail in the same window.')
param availabilityFailedLocations int

@description('Alert when more than this many /api requests answer 5xx in 10 minutes.')
param apiFailureThreshold int

@description('Alert when more than this many server exceptions are recorded in 10 minutes.')
param exceptionThreshold int

var deployTest = !empty(webAppFqdn)
var windowSize = availabilityTestFrequencySeconds == 300 ? 'PT5M' : 'PT15M'
var testName = 'webtest-${namePrefix}-ready-${environmentName}'

// ---------------------------------------------------------------------------
// Who hears about it: one email. The common alert schema gives every alert the same email layout.
// ---------------------------------------------------------------------------
resource actionGroup 'Microsoft.Insights/actionGroups@2023-01-01' = {
  name: 'ag-${namePrefix}-owner-${environmentName}'
  location: 'global'
  properties: {
    groupShortName: take('${namePrefix}-${environmentName}', 12)
    enabled: true
    emailReceivers: [
      {
        name: 'owner'
        emailAddress: alertEmail
        useCommonAlertSchema: true
      }
    ]
  }
}

// ---------------------------------------------------------------------------
// Availability: a standard test (one GET, TLS checked) on /health/ready, which reads the event store, so it fails
// when the app is down, cannot start, or cannot reach the database. /health/live only says the process runs.
// ---------------------------------------------------------------------------
resource availabilityTest 'Microsoft.Insights/webtests@2022-06-15' = if (deployTest) {
  name: testName
  location: location
  // Links the test to the Application Insights resource (its Availability blade lists it).
  tags: {
    'hidden-link:${appInsightsId}': 'Resource'
  }
  kind: 'standard'
  properties: {
    SyntheticMonitorId: testName
    Name: 'Hoss ${environmentName}: /health/ready'
    Description: 'GET https://${webAppFqdn}/health/ready answers 200 (docs/runbook.md).'
    Enabled: availabilityTestEnabled
    Frequency: availabilityTestFrequencySeconds
    // Covers a cold start (about 20 s) if the test ever meets a scaled-to-zero app; /health/ready itself answers
    // 503 at its own 8 s timeout when the database hangs.
    Timeout: 30
    Kind: 'standard'
    // A failed run is retried at once from the same location before it counts as failed.
    RetryEnabled: true
    Locations: [for id in availabilityTestLocations: { Id: id }]
    Request: {
      RequestUrl: 'https://${webAppFqdn}/health/ready'
      HttpVerb: 'GET'
      ParseDependentRequests: false
    }
    ValidationRules: {
      ExpectedHttpStatusCode: 200
      SSLCheck: true
      SSLCertRemainingLifetimeCheck: 7
    }
  }
}

resource availabilityAlert 'Microsoft.Insights/metricAlerts@2026-01-01' = if (deployTest) {
  name: 'alert-${namePrefix}-down-${environmentName}'
  location: 'global'
  properties: {
    description: 'Hoss ${environmentName} is down: /health/ready failed from ${availabilityFailedLocations} or more of ${length(availabilityTestLocations)} locations. docs/runbook.md#the-site-is-down'
    severity: 1
    enabled: availabilityTestEnabled
    scopes: [
      availabilityTest.id
      appInsightsId
    ]
    evaluationFrequency: 'PT1M'
    windowSize: windowSize
    criteria: {
      'odata.type': 'Microsoft.Azure.Monitor.WebtestLocationAvailabilityCriteria'
      webTestId: availabilityTest.id
      componentId: appInsightsId
      failedLocationCount: availabilityFailedLocations
    }
    autoMitigate: true
    actions: [
      { actionGroupId: actionGroup.id }
    ]
  }
}

// ---------------------------------------------------------------------------
// Errors: two log search alerts over the Application Insights data, every 5 minutes over the last 10. itemCount
// counts sampled items at their real weight. A database failover (a few seconds of 503 DatabaseUnavailable) stays
// under the thresholds; a broken deploy or a database that is gone does not.
// ---------------------------------------------------------------------------
resource apiFailuresAlert 'Microsoft.Insights/scheduledQueryRules@2026-03-01' = {
  name: 'alert-${namePrefix}-api-5xx-${environmentName}'
  location: location
  properties: {
    displayName: 'Hoss ${environmentName}: /api 5xx answers'
    description: 'More than ${apiFailureThreshold} /api requests answered 5xx in 10 minutes. docs/runbook.md#errors-on-the-api'
    severity: 2
    enabled: true
    scopes: [ appInsightsId ]
    evaluationFrequency: 'PT5M'
    windowSize: 'PT10M'
    criteria: {
      allOf: [
        {
          query: 'requests\n| where url has "/api/"\n| where toint(resultCode) >= 500\n| summarize Failures = sum(itemCount)'
          timeAggregation: 'Total'
          metricMeasureColumn: 'Failures'
          operator: 'GreaterThan'
          threshold: apiFailureThreshold
          failingPeriods: {
            numberOfEvaluationPeriods: 1
            minFailingPeriodsToAlert: 1
          }
        }
      ]
    }
    autoMitigate: true
    actions: {
      actionGroups: [ actionGroup.id ]
    }
  }
}

resource exceptionsAlert 'Microsoft.Insights/scheduledQueryRules@2026-03-01' = {
  name: 'alert-${namePrefix}-exceptions-${environmentName}'
  location: location
  properties: {
    displayName: 'Hoss ${environmentName}: server exceptions spike'
    description: 'More than ${exceptionThreshold} server exceptions in 10 minutes. docs/runbook.md#errors-on-the-api'
    severity: 2
    enabled: true
    scopes: [ appInsightsId ]
    evaluationFrequency: 'PT5M'
    windowSize: 'PT10M'
    criteria: {
      allOf: [
        {
          query: 'exceptions\n| summarize Exceptions = sum(itemCount)'
          timeAggregation: 'Total'
          metricMeasureColumn: 'Exceptions'
          operator: 'GreaterThan'
          threshold: exceptionThreshold
          failingPeriods: {
            numberOfEvaluationPeriods: 1
            minFailingPeriodsToAlert: 1
          }
        }
      ]
    }
    autoMitigate: true
    actions: {
      actionGroups: [ actionGroup.id ]
    }
  }
}

output actionGroupName string = actionGroup.name
output availabilityTestName string = deployTest ? availabilityTest.name : ''
