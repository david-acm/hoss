using '../main.bicep'

// Values the pipeline supplies come from environment variables (set in
// .github/workflows/deploy.yml from repository variables); the rest are fixed here.
param location = readEnvironmentVariable('AZURE_LOCATION', 'eastus2')
param resourceGroupName = readEnvironmentVariable('AZURE_RESOURCE_GROUP', 'rg-hoss-prod')
param environmentName = 'prod'
param namePrefix = 'hoss'

param containerImage = readEnvironmentVariable('CONTAINER_IMAGE', '')
param sqlAdminClientId = readEnvironmentVariable('SQL_ADMIN_CLIENT_ID', '')

// 0 = scale to zero (cheapest; lets the database auto-pause). 1 = always warm.
param minReplicas = int(readEnvironmentVariable('MIN_REPLICAS', '0'))
param databaseSku = readEnvironmentVariable('DATABASE_SKU', 'FreeServerless')

param monthlyBudgetAmount = 20
param budgetAlertEmail = readEnvironmentVariable('BUDGET_ALERT_EMAIL', '')
param budgetStartDate = readEnvironmentVariable('BUDGET_START_DATE', '')

// The owner's feedback inbox key (repository secret FEEDBACK_INBOX_KEY, set by owner-setup.sh --inbox-key); empty: off.
param feedbackInboxKey = readEnvironmentVariable('FEEDBACK_INBOX_KEY', '')
