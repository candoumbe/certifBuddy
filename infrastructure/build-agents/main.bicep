// Managed DevOps Pool hosting Windows and Linux agents for the pipelines.
// Agents are created on demand (no standby VM): you only pay while a job runs.

targetScope = 'resourceGroup'

@description('Azure region of the pool and its Dev Center.')
param location string = resourceGroup().location

@description('Region of the agent VMs. It must have Managed DevOps Pools quota for the VM family.')
param poolLocation string = location

@description('Globally unique pool name. It is also the agent pool name in Azure DevOps.')
@minLength(3)
@maxLength(44)
param poolName string = 'certifbuddy-mdp'

@description('Dev Center name (required parent for Managed DevOps Pools).')
@minLength(3)
@maxLength(26)
param devCenterName string = 'certifbuddy-devcenter'

@description('Dev Center project name.')
@minLength(3)
@maxLength(63)
param devCenterProjectName string = 'certifbuddy-build'

@description('Azure DevOps organization URL, e.g. https://dev.azure.com/contoso.')
param azureDevOpsOrganizationUrl string

@description('Azure DevOps projects allowed to use the pool.')
@minLength(1)
param azureDevOpsProjects array

@description('VM size of each agent. Must support Generation 2 images.')
param agentVmSize string = 'Standard_D4ads_v5'

@description('Azure Pipelines image providing Windows Server 2025 and Visual Studio 2026.')
param agentImage string = 'windows-2025-g2/latest'

@description('Azure Pipelines Linux image used to deploy the website.')
param websiteAgentImage string = 'ubuntu-24.04-g2/latest'

@description('Maximum number of agents running at the same time.')
@minValue(1)
@maxValue(10)
param maximumConcurrency int = 1

@description('Tags applied to every resource.')
param tags object = {
  project: 'CertifBuddy'
  purpose: 'ci-cd-agents'
}

resource devCenter 'Microsoft.DevCenter/devcenters@2024-02-01' = {
  name: devCenterName
  location: location
  tags: tags
}

resource devCenterProject 'Microsoft.DevCenter/projects@2024-02-01' = {
  name: devCenterProjectName
  location: location
  tags: tags
  properties: {
    devCenterId: devCenter.id
  }
}

module pool 'br/public:avm/res/dev-ops-infrastructure/pool:0.8.0' = {
  name: 'pool-${poolName}'
  params: {
    name: poolName
    location: poolLocation
    tags: tags
    devCenterProjectResourceId: devCenterProject.id
    concurrency: maximumConcurrency
    fabricProfileSkuName: agentVmSize
    images: [
      {
        wellKnownImageName: agentImage
      }
      {
        wellKnownImageName: websiteAgentImage
      }
    ]
    // Fresh VM per job: the signing certificate never survives a run.
    agentProfile: {
      kind: 'Stateless'
    }
    organizationProfile: {
      kind: 'AzureDevOps'
      organizations: [
        {
          url: azureDevOpsOrganizationUrl
          projects: azureDevOpsProjects
          parallelism: maximumConcurrency
          openAccess: false
        }
      ]
      permissionProfile: {
        kind: 'CreatorOnly'
      }
    }
  }
}

output poolName string = pool.outputs.name
output poolResourceId string = pool.outputs.resourceId
