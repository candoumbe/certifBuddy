#Requires -Version 7
<#
.SYNOPSIS
    Creates or updates the Managed DevOps Pool used by azure-pipelines.yml.
.DESCRIPTION
    Registers the required resource providers, creates the resource group, then
    deploys main.bicep. Run it with an Azure account that is also a member of the
    Azure DevOps project with project-level agent pools Administrator/Creator rights.
.EXAMPLE
    ./infrastructure/build-agents/Deploy-BuildAgentPool.ps1 -WhatIf
#>
[CmdletBinding(SupportsShouldProcess)]
param(
    [string] $ResourceGroup = 'certif-buddy-build',
    [string] $Location = 'westeurope',
    [string] $SubscriptionId
)

$ErrorActionPreference = 'Stop'

function Invoke-Az {
    & az @args
    if ($LASTEXITCODE -ne 0) { throw "az $($args -join ' ') failed." }
}

if ($SubscriptionId) { Invoke-Az account set --subscription $SubscriptionId }
$account = Invoke-Az account show --query '{name:name, user:user.name}' -o json | ConvertFrom-Json
Write-Host "Subscription: $($account.name) - account: $($account.user)"

$template = Join-Path $PSScriptRoot 'main.bicep'
$parameters = Join-Path $PSScriptRoot 'main.bicepparam'

if (-not $PSCmdlet.ShouldProcess($ResourceGroup, 'Deploy Managed DevOps Pool')) {
    if ((Invoke-Az group exists --name $ResourceGroup) -eq 'true') {
        Invoke-Az deployment group what-if --resource-group $ResourceGroup --template-file $template --parameters $parameters
    }
    else {
        Write-Host "Resource group $ResourceGroup does not exist yet: every resource would be created."
    }
    return
}

foreach ($provider in 'Microsoft.DevOpsInfrastructure', 'Microsoft.DevCenter') {
    if ((Invoke-Az provider show --namespace $provider --query registrationState -o tsv) -ne 'Registered') {
        Write-Host "Registering $provider..."
        Invoke-Az provider register --namespace $provider --wait
    }
}

Invoke-Az group create --name $ResourceGroup --location $Location --tags project=CertifBuddy purpose=ci-cd-agents -o none
Invoke-Az deployment group create --resource-group $ResourceGroup --name managed-devops-pool `
    --template-file $template --parameters $parameters --query properties.outputs -o json
