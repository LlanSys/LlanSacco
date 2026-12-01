@description('The primary location for all resources.')
param location string = resourceGroup().location

@description('The unique prefix for naming resources.')
param resourcePrefix string = 'btapp'

@description('The administrator login for the PostgreSQL flexible server.')
param postgresAdministratorLogin string

@description('The administrator password for the PostgreSQL flexible server.')
@secure()
param postgresAdministratorLoginPassword string

@description('The deployment target for the web layer.')
@allowed([
  'app-service'
  'container-apps'
])
param deploymentTarget string = 'container-apps'

@description('Creates or explicitly repairs the public Container App bootstrap revisions. Keep false for infrastructure-only reruns after application images have been deployed.')
param manageContainerApps bool = true

@description('Optional Azure Cache for Redis connection string. When empty, cache falls back to the configured non-Azure provider.')
@secure()
param azureCacheConnectionString string = ''

@description('The OTLP endpoint for application telemetry (e.g. Grafana Cloud).')
param otlpEndpoint string = ''

@description('The OTLP headers (e.g. Authorization=Basic ...)')
@secure()
param otlpHeaders string = ''

@description('Observability mode. azure-monitor: provisions Log Analytics and Application Insights and stores Container Apps platform logs in Log Analytics. otlp-only: provisions neither; application logs, traces and metrics go only to the OTLP endpoint (set otlpEndpoint), and Container Apps platform logs are not stored, although live log streaming still works.')
@allowed([
  'azure-monitor'
  'otlp-only'
])
param observabilityMode string = 'azure-monitor'
var useAzureMonitor = observabilityMode == 'azure-monitor'

@description('Object ID of the provisioning workflow service principal. It is granted secret read on the stamp Key Vault to report the workspace connection string.')
param provisionerPrincipalId string = ''

// Resource Names
var postgresServerName = '${resourcePrefix}-sql-${uniqueString(resourceGroup().id)}'
var logAnalyticsName = '${resourcePrefix}-law-${uniqueString(resourceGroup().id)}'
var acaEnvName = '${resourcePrefix}-env-${uniqueString(resourceGroup().id)}'
var apiAppName = '${resourcePrefix}-api'
var uiAppName = '${resourcePrefix}-ui'
var appServicePlanName = '${resourcePrefix}-asp'
var redisName = '${resourcePrefix}-redis-${uniqueString(resourceGroup().id)}'
var appInsightsName = '${resourcePrefix}-ai-${uniqueString(resourceGroup().id)}'
var keyVaultName = take('${resourcePrefix}kv${uniqueString(resourceGroup().id)}', 24)
var keyVaultUri = 'https://${keyVaultName}${environment().suffixes.keyvaultDns}/'
var storageAccountName = take('${resourcePrefix}st${uniqueString(resourceGroup().id)}', 24)
#disable-next-line BCP318
var apiPrincipalId = deploymentTarget == 'container-apps' ? (containerApps.outputs.?apiPrincipalId ?? '') : (appService.outputs.?apiPrincipalId ?? '')

module postgres '../modules/postgres.bicep' = {
  name: 'postgresDeploy'
  params: {
    serverName: postgresServerName // Using same naming convention for simplicity
    databaseName: 'bt'
    administratorLogin: postgresAdministratorLogin
    administratorLoginPassword: postgresAdministratorLoginPassword
    location: location
    allowAzureIps: true
  }
}

module logAnalytics '../modules/loganalytics.bicep' = if (useAzureMonitor) {
  name: 'logAnalyticsDeploy'
  params: {
    logAnalyticsWorkspaceName: logAnalyticsName
    location: location
  }
}

module containerApps '../modules/containerapps.bicep' = if (deploymentTarget == 'container-apps') {
  name: 'acaDeploy'
  params: {
    environmentName: acaEnvName
    platformLogsToLogAnalytics: useAzureMonitor
    logAnalyticsCustomerId: useAzureMonitor ? logAnalytics!.outputs.customerId : ''
    logAnalyticsSharedKey: useAzureMonitor ? logAnalyticsWorkspace!.listKeys().primarySharedKey : ''
    apiAppName: apiAppName
    uiAppName: uiAppName
    location: location
    keyVaultUri: keyVaultUri
    storageAccountName: storageAccountName
    dataProtectionKeyIdentifier: '${keyVaultUri}keys/dataprotection'
    manageContainerApps: manageContainerApps
    otlpEndpoint: otlpEndpoint
    otlpHeaders: otlpHeaders
  }
}

module appService '../modules/appservice.bicep' = if (deploymentTarget == 'app-service') {
  name: 'appServiceDeploy'
  params: {
    appServicePlanName: appServicePlanName
    apiAppName: apiAppName
    uiAppName: uiAppName
    location: location
    keyVaultUri: keyVaultUri
    storageAccountName: storageAccountName
    dataProtectionKeyIdentifier: '${keyVaultUri}keys/dataprotection'
    otlpEndpoint: otlpEndpoint
    otlpHeaders: otlpHeaders
  }
}

// Existing-resource references for reading access keys without exposing them as module outputs.
resource logAnalyticsWorkspace 'Microsoft.OperationalInsights/workspaces@2022-10-01' existing = if (useAzureMonitor) {
  name: logAnalyticsName
}

resource redisCache 'Microsoft.Cache/redis@2023-08-01' existing = if (empty(azureCacheConnectionString)) {
  name: redisName
}

module redis '../modules/redis.bicep' = if (empty(azureCacheConnectionString)) {
  name: 'redisDeploy'
  params: {
    redisCacheName: redisName
    location: location
  }
}

module appInsights '../modules/appinsights.bicep' = if (useAzureMonitor) {
  name: 'appInsightsDeploy'
  params: {
    appInsightsName: appInsightsName
    location: location
    logAnalyticsWorkspaceId: logAnalytics!.outputs.logAnalyticsWorkspaceId
  }
}

var serviceBusName = '${resourcePrefix}-sb-${uniqueString(resourceGroup().id)}'

module serviceBus '../modules/servicebus.bicep' = {
  name: 'serviceBusDeploy'
  params: {
    namespaceName: serviceBusName
    location: location
    sku: 'Standard'
  }
}

var communicationServiceName = '${resourcePrefix}-email-${uniqueString(resourceGroup().id)}'

module communication '../modules/communication.bicep' = {
  name: 'communicationDeploy'
  params: {
    communicationServiceName: communicationServiceName
    emailServiceName: '${communicationServiceName}-es'
    location: 'global'
  }
}

module keyVault '../modules/keyvault.bicep' = {
  name: 'keyVaultDeploy'
  params: {
    keyVaultName: keyVaultName
    location: location
    apiPrincipalId: apiPrincipalId
    provisionerPrincipalId: provisionerPrincipalId
#disable-next-line BCP318
    databaseConnectionString: 'Host=${postgres.outputs.?serverFullyQualifiedDomainName ?? ''};Port=5432;Database=${postgres.outputs.?databaseName ?? ''};Username=${postgresAdministratorLogin};Password=${postgresAdministratorLoginPassword};Ssl Mode=Require;Trust Server Certificate=false;'
    serviceBusNamespaceName: serviceBus.outputs.serviceBusNamespaceName
    azureCacheConnectionString: !empty(azureCacheConnectionString) ? azureCacheConnectionString : '${redis!.outputs.redisHostName},abortConnect=false,ssl=true,password=${redisCache!.listKeys().primaryKey}'
    communicationConnectionString: communication.outputs.communicationConnectionString
    communicationFromAddress: communication.outputs.communicationFromAddress
    appInsightsConnectionString: useAzureMonitor ? appInsights!.outputs.appInsightsConnectionString : ''
  }
}

module storageAccount '../modules/storage.bicep' = {
  name: 'storageAccountDeploy'
  params: {
    storageAccountName: storageAccountName
    location: location
    apiPrincipalId: apiPrincipalId
  }
}

#disable-next-line BCP318
output postgresServerFqdn string = postgres.outputs.?serverFullyQualifiedDomainName ?? ''
#disable-next-line BCP318
output sqlDatabaseName string = postgres.outputs.?databaseName ?? ''

#disable-next-line BCP318
output apiHost string = deploymentTarget == 'container-apps' ? (containerApps.outputs.?apiFqdn ?? '') : (appService.outputs.?apiDefaultHostName ?? '')
#disable-next-line BCP318
output uiHost string = deploymentTarget == 'container-apps' ? (containerApps.outputs.?uiFqdn ?? '') : (appService.outputs.?uiDefaultHostName ?? '')

@description('The stamp Key Vault. The provisioning workflow reads the workspace connection string from it.')
output keyVaultName string = keyVaultName
