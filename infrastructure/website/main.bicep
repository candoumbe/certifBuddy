targetScope = 'resourceGroup'

@description('Nom de la ressource Azure Static Web Apps.')
@minLength(2)
@maxLength(40)
param siteName string

@description('Région Azure prise en charge par Static Web Apps.')
param location string

@description('Offre Static Web Apps.')
@allowed([
  'Free'
  'Standard'
])
param sku string = 'Free'

@description('Étiquettes appliquées au site.')
param tags object

module site 'br/public:avm/res/web/static-site:0.9.0' = {
  params: {
    name: siteName
    location: location
    sku: sku
    tags: tags
    publicNetworkAccess: 'Enabled'
    stagingEnvironmentPolicy: 'Disabled'
    enableTelemetry: false
  }
}

output siteName string = site.outputs.name
output siteResourceId string = site.outputs.resourceId
output siteUrl string = 'https://${site.outputs.defaultHostname}'
