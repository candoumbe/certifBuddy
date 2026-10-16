param appServiceName string
param appServicePlanName string
param appServicePlanSkuName string
param appServicePlanSkuTier string
param location string
param tags object

@description('Clerk issuer URL for the application instance.')
param clerkIssuer string

@description('Public Clerk publishable key.')
param clerkPublishableKey string

@description('Expected API audience in the Clerk JWT template.')
param clerkAudience string

@description('Clerk JWT template name.')
param clerkJwtTemplate string

@description('Comma-separated exact browser origins allowed to issue Clerk tokens.')
param clerkAuthorizedParties string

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
          name: 'Clerk__Issuer'
          value: clerkIssuer
        }
        {
          name: 'Clerk__PublishableKey'
          value: clerkPublishableKey
        }
        {
          name: 'Clerk__Audience'
          value: clerkAudience
        }
        {
          name: 'Clerk__JwtTemplate'
          value: clerkJwtTemplate
        }
        {
          name: 'Clerk__AuthorizedParties'
          value: clerkAuthorizedParties
        }
      ]
    }
  }
  tags: tags
}

output appServiceName string = appService.name
output principalId string = appService.identity.principalId
output outboundIpAddresses string = appService.properties.outboundIpAddresses
