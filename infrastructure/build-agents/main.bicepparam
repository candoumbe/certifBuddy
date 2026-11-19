using './main.bicep'

// Default Managed DevOps Pools quota of this subscription: 0 vCPU in westeurope, 5 in swedencentral.
param poolLocation = 'swedencentral'

param azureDevOpsOrganizationUrl = 'https://dev.azure.com/jeanbarbaroux'
param azureDevOpsProjects = [
  'Certif_Buddy'
]
