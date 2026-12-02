<#
.SYNOPSIS
Initializes local development, CI/CD configuration, and Azure identity dependencies.
.EXAMPLE
./Initialize-Installation.ps1 -Mode Local
.EXAMPLE
./Initialize-Installation.ps1 -Mode Cloud -SqlAuthentication SqlAuth
.EXAMPLE
./Initialize-Installation.ps1 -Mode Cloud -Stage Complete
#>
[CmdletBinding()]
param(
    [ValidatePattern('^[A-Za-z_][A-Za-z0-9_]*(\.[A-Za-z_][A-Za-z0-9_]*)*$')][string]$CompanyName = 'Goodtocode',
    [ValidatePattern('^[A-Za-z_][A-Za-z0-9_]*$')][string]$ProductName = 'AgentStart',
    [ValidateSet('Local', 'Cloud', 'Both')][string]$Mode = 'Local',
    [ValidateSet('Prepare', 'Complete', 'Check')][string]$Stage = 'Prepare',
    [ValidateSet('development', 'production')][string]$Environment = 'development',
    [string]$Instance = '100',
    [string]$SignInTenantId,
    [string]$SignInInstanceUrl = 'https://login.microsoftonline.com/',
    [string]$WorkloadTenantId,
    [string]$SubscriptionId,
    [string]$GitHubOwner,
    [string]$GitHubRepository,
    [string]$GitHubPrincipalName,
    [string]$ResourceGroupName,
    [ValidateSet('EntraOnly', 'SqlAuth')][string]$SqlAuthentication = 'EntraOnly',
    [string]$SqlAdministratorGroupObjectId,
    [string]$AzureOpenAIEndpoint,
    [switch]$CreateRepository,
    [switch]$SkipDatabase,
    [switch]$RotateSecrets,
    [switch]$InstallPrerequisites
)
$setupArguments = @{} + $PSBoundParameters
$setupArguments.CompanyName = $CompanyName
$setupArguments.ProductName = $ProductName
$setupArguments.SignInInstanceUrl = $SignInInstanceUrl
& "$PSScriptRoot/.github/scripts/setup/Initialize-Product.ps1" -RepositoryRoot $PSScriptRoot @setupArguments