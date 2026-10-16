param appServiceName string
param appServicePlanName string
param appServicePlanSkuName string
param appServicePlanSkuTier string
param location string
param tags object

@description('Tenant admitted by the application.')
param entraTenantId string

@description('Dedicated Entra API application client ID.')
param entraApiClientId string

@description('Dedicated Entra SPA application client ID.')
param entraPortalClientId string

resource appServicePlan 'Microsoft.Web/serverfarms@2024-11-01' = {
  name: appServicePlanName
  location: location
  kind: 'linux'
  sku: {
    name: appServicePlanSkuName
    tier: appServicePlanSkuTier
    capacity: 1
  }
  properties: {
    reserved: true
  }
  tags: tags
}

resource appService 'Microsoft.Web/sites@2024-11-01' = {
  name: appServiceName
  location: location
  kind: 'app,linux'
  identity: {
    type: 'SystemAssigned'
  }
  properties: {
    serverFarmId: appServicePlan.id
    httpsOnly: true
    siteConfig: {
      alwaysOn: true
      ftpsState: 'Disabled'
      healthCheckPath: '/api/health'
      http20Enabled: true
      linuxFxVersion: 'DOTNETCORE|10.0'
      minTlsVersion: '1.2'
      appSettings: [
        {
          name: 'ASPNETCORE_ENVIRONMENT'
          value: 'Production'
        }
        {
          name: 'WEBSITE_RUN_FROM_PACKAGE'
          value: '1'
        }
        {
          name: 'Entra__TenantId'
          value: entraTenantId
        }
        {
          name: 'Entra__ApiClientId'
          value: entraApiClientId
        }
        {
          name: 'Entra__PortalClientId'
          value: entraPortalClientId
        }
      ]
    }
  }
  tags: tags
}

output appServiceName string = appService.name
output principalId string = appService.identity.principalId
output outboundIpAddresses string = appService.properties.outboundIpAddresses
