using './main.bicep'

param siteName = 'certifbuddy-website'
param location = 'westeurope'
param sku = 'Free'
param tags = {
  project: 'CertifBuddy'
  environment: 'production'
  owner: 'CertifBuddy'
}
