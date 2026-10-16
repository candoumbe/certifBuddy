targetScope = 'resourceGroup'

@description('Azure region for all regional resources.')
param location string

@description('Environment name used in resource names and tags.')
@allowed([
  'dev'
  'staging'
  'production'
])
param environmentName string

@description('App Service plan SKU name, such as B1 or P0v3. Select based on the approved budget and background-processing requirements.')
param appServicePlanSkuName string

@description('App Service plan SKU tier, matching the selected plan SKU.')
@allowed([
  'Basic'
  'Standard'
  'Premium'
  'PremiumV2'
  'PremiumV3'
  'Isolated'
  'IsolatedV2'
])
param appServicePlanSkuTier string

@description('Storage account SKU, selected after redundancy and cost review.')
param storageSkuName string

@description('Azure SQL Database SKU name, selected after cost and capacity review.')
param sqlSkuName string

@description('Azure SQL Database SKU tier, matching the selected SQL SKU.')
param sqlSkuTier string

@description('Azure SQL Database vCore capacity, matching the selected SQL SKU.')
@minValue(1)
param sqlCapacity int

@description('Microsoft Entra administrator login for the Azure SQL logical server.')
param sqlAdminLogin string

@description('Object ID of the Microsoft Entra SQL administrator.')
param sqlAdminObjectId string

@description('Tenant ID containing the Microsoft Entra SQL administrator.')
param sqlAdminTenantId string

@description('Clerk issuer URL for the application instance.')
param clerkIssuer string

@description('Public Clerk publishable key; never pass the Clerk secret key here.')
param clerkPublishableKey string

@description('Comma-separated exact browser origins allowed to issue Clerk tokens.')
param clerkAuthorizedParties string

@description('Audience configured in the Clerk JWT template.')
param clerkAudience string = 'certif-buddy-api'

@description('JWT template name configured in Clerk and requested by the portal.')
param clerkJwtTemplate string = 'certif-buddy-api'

@description('Resource owner tag value.')
param ownerTag string

@description('Common resource tags.')
param tags object = {
  application: 'certif-buddy'
  environment: environmentName
  managedBy: 'bicep'
  owner: ownerTag
}

var nameSuffix = uniqueString(subscription().id, resourceGroup().id, environmentName)
var appServiceName = 'cb-${nameSuffix}'
var appServicePlanName = 'asp-cb-${environmentName}-${nameSuffix}'
var sqlServerName = 'sql-cb-${environmentName}-${nameSuffix}'
var sqlDatabaseName = 'certif-buddy-${environmentName}'
var storageAccountName = 'cb${nameSuffix}'

module appService 'modules/app-service.bicep' = {
  name: 'app-service'
  params: {
    appServiceName: appServiceName
    appServicePlanName: appServicePlanName
    appServicePlanSkuName: appServicePlanSkuName
    appServicePlanSkuTier: appServicePlanSkuTier
    clerkIssuer: clerkIssuer
    clerkPublishableKey: clerkPublishableKey
    clerkAudience: clerkAudience
    clerkJwtTemplate: clerkJwtTemplate
    clerkAuthorizedParties: clerkAuthorizedParties
    location: location
    tags: tags
  }
}

module sql 'modules/sql.bicep' = {
  name: 'sql'
  params: {
    allowedIpAddresses: split(appService.outputs.outboundIpAddresses, ',')
    databaseName: sqlDatabaseName
    location: location
    serverName: sqlServerName
    sqlAdminLogin: sqlAdminLogin
    sqlAdminObjectId: sqlAdminObjectId
    sqlAdminTenantId: sqlAdminTenantId
    sqlCapacity: sqlCapacity
    sqlSkuName: sqlSkuName
    sqlSkuTier: sqlSkuTier
    tags: tags
  }
}

module storage 'modules/storage.bicep' = {
  name: 'storage'
  params: {
    allowedIpAddresses: split(appService.outputs.outboundIpAddresses, ',')
    appServicePrincipalId: appService.outputs.principalId
    location: location
    storageSkuName: storageSkuName
    storageAccountName: storageAccountName
    tags: tags
  }
}

output appServiceName string = appService.outputs.appServiceName
output sqlServerFqdn string = sql.outputs.serverFqdn
output sqlDatabaseName string = sql.outputs.databaseName
output storageAccountName string = storage.outputs.storageAccountName
