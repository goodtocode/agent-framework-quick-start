<#
.SYNOPSIS
Federates an App Service managed identity as a confidential-client assertion for an Entra app registration.
.DESCRIPTION
Creates or validates the federated identity credential required by Microsoft.Identity.Web's
managed-identity client credential mode. The service-principal object ID is used as the
federation subject; the application/client ID identifies the target registration.
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)][guid]$ApplicationClientId,
    [Parameter(Mandatory)][guid]$ManagedIdentityPrincipalId,
    [Parameter(Mandatory)][guid]$TenantId,
    [string]$CredentialName = 'appservice-managed-identity'
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

if ($ApplicationClientId -eq [guid]::Empty -or $ManagedIdentityPrincipalId -eq [guid]::Empty -or $TenantId -eq [guid]::Empty) {
    throw 'Application, managed identity, and tenant IDs must be non-placeholder GUIDs.'
}

$credentialsJson = az ad app federated-credential list --id $ApplicationClientId --output json
if ($LASTEXITCODE -ne 0) { throw 'Unable to read the Web app registration federated credentials.' }
$credentials = @($credentialsJson | ConvertFrom-Json)
$expectedIssuer = "https://login.microsoftonline.com/$TenantId/v2.0"
$expectedSubject = $ManagedIdentityPrincipalId.ToString()
$expectedAudience = 'api://AzureADTokenExchange'
$existing = @($credentials | Where-Object { $_.name -eq $CredentialName })
if ($existing.Count -gt 1) { throw "Multiple federated credentials named '$CredentialName' exist." }
if ($existing.Count -eq 1) {
    if ($existing[0].issuer -ne $expectedIssuer -or $existing[0].subject -ne $expectedSubject -or $expectedAudience -notin @($existing[0].audiences)) {
        throw "Federated credential '$CredentialName' belongs to a different issuer, subject, or audience. Reconcile it explicitly."
    }
    Write-Host 'App Service managed-identity federation already configured.'
    return
}

$matching = @($credentials | Where-Object {
    $_.issuer -eq $expectedIssuer -and
    $_.subject -eq $expectedSubject -and
    $expectedAudience -in @($_.audiences)
})
if ($matching.Count -gt 0) {
    Write-Host 'App Service managed-identity federation already configured under another credential name.'
    return
}

$parameters = @{
    name = $CredentialName
    issuer = $expectedIssuer
    subject = $expectedSubject
    description = 'App Service managed identity credential'
    audiences = @($expectedAudience)
}
$parameterFile = Join-Path ([IO.Path]::GetTempPath()) "federated-credential-$([guid]::NewGuid().ToString('N')).json"
try {
    $parameters | ConvertTo-Json -Compress | Set-Content -LiteralPath $parameterFile -Encoding utf8NoBOM
    az ad app federated-credential create --id $ApplicationClientId --parameters "@$parameterFile" --output none
    if ($LASTEXITCODE -ne 0) { throw 'Unable to create the App Service managed-identity federated credential.' }
}
finally {
    if (Test-Path -LiteralPath $parameterFile) { Remove-Item -LiteralPath $parameterFile -Force }
}
Write-Host 'App Service managed-identity federation configured.'
