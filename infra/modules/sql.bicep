param allowedIpAddresses string[]
param databaseName string
param location string
param serverName string
param sqlAdminLogin string
param sqlAdminObjectId string
param sqlAdminTenantId string
param sqlCapacity int
param sqlSkuName string
param sqlSkuTier string
param tags object

resource sqlServer 'Microsoft.Sql/servers@2023-08-01' = {
  name: serverName
  location: location
  properties: {
    administrators: {
      administratorType: 'ActiveDirectory'
      azureADOnlyAuthentication: true
      login: sqlAdminLogin
      principalType: 'User'
      sid: sqlAdminObjectId
      tenantId: sqlAdminTenantId
    }
    minimalTlsVersion: '1.2'
    publicNetworkAccess: 'Enabled'
    version: '12.0'
  }
  tags: tags
}

resource sqlDatabase 'Microsoft.Sql/servers/databases@2023-08-01' = {
  parent: sqlServer
  name: databaseName
  location: location
  sku: {
    name: sqlSkuName
    tier: sqlSkuTier
    capacity: sqlCapacity
  }
  properties: {
    collation: 'SQL_Latin1_General_CP1_CI_AS'
  }
  tags: tags
}

resource appServiceFirewallRules 'Microsoft.Sql/servers/firewallRules@2021-11-01' = [for (ipAddress, index) in allowedIpAddresses: {
  parent: sqlServer
  name: 'app-service-${index}'
  properties: {
    startIpAddress: ipAddress
    endIpAddress: ipAddress
  }
}]

output serverFqdn string = sqlServer.properties.fullyQualifiedDomainName
output databaseName string = sqlDatabase.name
