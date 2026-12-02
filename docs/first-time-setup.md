# First-time setup

Follow steps 1-3 from the repository root in PowerShell 7. Step 1 is sufficient for
a new developer PC; steps 2-3 deploy **development**.
Stop on errors; do not continue to the next block until the current step succeeds.

For a rebranded clone, review and apply `Update-Branding.ps1` first. The default
product and workflow prefix used below is `AgentStart` / `agentstart`; replace the
workflow names in GitHub if you rebrand.

## 1. Configure this PC and its registrations

Run on Windows in PowerShell. These commands install tools and accept their package
agreements; restart the terminal afterward to refresh PATH. Winget may report that a
package is already installed; investigate other installation errors before proceeding:

```powershell
winget install --id Microsoft.PowerShell --exact --source winget --accept-package-agreements --accept-source-agreements
winget install --id Microsoft.DotNet.SDK.10 --exact --source winget --accept-package-agreements --accept-source-agreements
winget install --id Git.Git --exact --source winget --accept-package-agreements --accept-source-agreements
winget install --id Microsoft.AzureCLI --exact --source winget --accept-package-agreements --accept-source-agreements
winget install --id GitHub.cli --exact --source winget --accept-package-agreements --accept-source-agreements
```

If LocalDB is missing and Visual Studio Community 2022 is not installed, this installs
the IDE and its LocalDB component (not just LocalDB):

```powershell
winget install --id Microsoft.VisualStudio.2022.Community --exact --source winget --accept-package-agreements --accept-source-agreements --override '--wait --passive --norestart --add Microsoft.VisualStudio.Component.SQL.LocalDB.Runtime'
```

If Visual Studio 2022 is already installed without LocalDB, add the component to the
installation path shown by the first command. The installer may request elevation:

```powershell
& "${env:ProgramFiles(x86)}\Microsoft Visual Studio\Installer\vswhere.exe" -products '*' -version '[17.0,18.0)' -property installationPath
$vsPath = Read-Host 'Enter the path of a Visual Studio 2022 Community, Professional or Enterprise installation'
$installer = "${env:ProgramFiles(x86)}\Microsoft Visual Studio\Installer\vs_installer.exe"
$process = Start-Process $installer -ArgumentList "modify --installPath `"$vsPath`" --add Microsoft.VisualStudio.Component.SQL.LocalDB.Runtime --passive --wait --norestart" -Wait -PassThru
if ($process.ExitCode -notin 0, 3010) { throw "Visual Studio installer failed: $($process.ExitCode)" }
```

Restart PowerShell 7, open the repository root, and sign in using an operator authorized
to manage registrations, grant consent and configure deployment access:

```powershell
dotnet --list-sdks
git --version
sqllocaldb versions
az version
gh --version
az login
az account list --output table
az account set --subscription (Read-Host 'Workload subscription ID')
az account show --output table
gh auth login
gh auth status
```

Have an existing sign-in tenant and approved Azure OpenAI endpoint and key; the template
does not provision them.

From the repository root:

```powershell
.\Initialize-Installation.ps1 -Mode Local -Stage Prepare
```

Supply the sign-in tenant ID and Azure OpenAI endpoint when prompted. The authority
defaults to `https://login.microsoftonline.com/`, even if an earlier run used a
different authority. For an External ID or other custom authority, supply
`-SignInInstanceUrl` explicitly on **every** Local, Cloud Prepare and Cloud Complete run:

```powershell
.\Initialize-Installation.ps1 -Mode Local -Stage Prepare -SignInInstanceUrl (Read-Host 'Sign-in authority URL')
```

Enter the Azure OpenAI key only at the private prompt. The installer reconciles
registrations and consent, writes project user-secrets, and applies existing LocalDB
migrations. Use `-SkipDatabase` only when local SQL is not needed. Existing credentials
are not deleted. User-secrets are unencrypted; do not print, commit or export them.

Start API and Web in **separate terminals**:

```powershell
dotnet run --project .\src\Presentation.Api --launch-profile SelfHost
```

```powershell
dotnet run --project .\src\Presentation.Web --launch-profile SelfHost
```

## 2. Prepare GitHub and run IaC

For Entra-only SQL, Complete requires an existing workload-tenant security group, an
authorized SQL administrator and network access; Contributor alone is insufficient.
Find the group's object ID:

```powershell
az ad group list --display-name (Read-Host 'SQL administrator group display name') --query '[].{name:displayName,id:id,securityEnabled:securityEnabled}' --output table
```

From the same clone and PC:

```powershell
.\Initialize-Installation.ps1 -Mode Cloud -Stage Prepare -Environment development
```

Answer the workload tenant, subscription, GitHub owner/repository and SQL administrator
group prompts. Prepare reconciles the template's confidential-client registrations,
GitHub environment, deployment federation and required secrets. It may add the
authenticated user as a production reviewer if none exists; review environment
protection and administrator bypass settings. Private repositories require GitHub
Enterprise for required reviewers.

For a new default-named resource group only, create it before the what-if:

```powershell
az group create --name agentstart-dev-wus2-100-rg --location westus2 --output none
```

Adjust the name and location if the workflow naming slots were changed. The current branch
must already be published; GitHub also requires the dispatch workflow
on the default branch and environment rules permitting the feature branch. For an existing
resource group, dispatch a non-deploying what-if run:

```powershell
$repo = gh repo view --json nameWithOwner --jq .nameWithOwner
$branch = git branch --show-current
if (-not $repo -or -not $branch) { throw 'Select the repository and reviewed feature branch first.' }
gh workflow run agentstart-iac.yml --repo $repo --ref $branch -f environment=development -f runcd=false
if ($LASTEXITCODE -ne 0) { throw 'IaC what-if dispatch failed.' }
gh run list --repo $repo --workflow agentstart-iac.yml --branch $branch --limit 10
gh run watch (Read-Host 'What-if run ID') --repo $repo --exit-status
```

If the new run is not yet listed, rerun `gh run list` rather than dispatching again.
Inspect the what-if run and review SQL administrator, ownership and backups:

```powershell
$repo = gh repo view --json nameWithOwner --jq .nameWithOwner
gh run view (Read-Host 'What-if run ID') --repo $repo --log
```

Then dispatch IaC. `runcd=true` does not pause before deployment:

```powershell
$repo = gh repo view --json nameWithOwner --jq .nameWithOwner
$branch = git branch --show-current
if (-not $repo -or -not $branch) { throw 'Select the repository and reviewed feature branch first.' }
gh workflow run agentstart-iac.yml --repo $repo --ref $branch -f environment=development -f runcd=true
if ($LASTEXITCODE -ne 0) { throw 'IaC dispatch failed.' }
gh run list --repo $repo --workflow agentstart-iac.yml --branch $branch --limit 10
gh run watch (Read-Host 'IaC deployment run ID') --repo $repo --exit-status
```

## 3. Complete setup and deploy the app

After IaC succeeds, on the same PC and in the same clone:

```powershell
.\Initialize-Installation.ps1 -Mode Cloud -Stage Complete -Environment development
```

Enter the same workload tenant, subscription, GitHub owner/repository, resource group,
environment and instance used for Prepare when prompted. The template retains some
session state, but prompts again for these cloud values.

Deploy the app:

```powershell
$repo = gh repo view --json nameWithOwner --jq .nameWithOwner
$branch = git branch --show-current
if (-not $repo -or -not $branch) { throw 'Select the repository and reviewed feature branch first.' }
gh workflow run agentstart-app.yml --repo $repo --ref $branch -f environment=development -f runcd=true
if ($LASTEXITCODE -ne 0) { throw 'App workflow dispatch failed.' }
gh run list --repo $repo --workflow agentstart-app.yml --branch $branch --limit 10
gh run watch (Read-Host 'App deployment run ID') --repo $repo --exit-status
```

Open the deployed Web app, then verify sign-in and a real SQL-backed operation:

```powershell
$targets = & .\.github\scripts\cd\Get-WorkloadDeployment.ps1 -ResourceGroupName 'agentstart-dev-wus2-100-rg' -DeploymentName 'workload-digitalproduct'
Start-Process $targets.webEndpoint
```

If watching a run fails, watch that same run ID instead of dispatching another:

```powershell
$repo = gh repo view --json nameWithOwner --jq .nameWithOwner
gh run watch (Read-Host 'Existing run ID') --repo $repo --exit-status
```

This template retains its existing External ID/confidential-client authentication;
hosted runtime MI is not configured by this initializer. Entra-only SQL can use its
separate API managed identity. Azure OpenAI continues to use its API key.

## Retry and options

- Retry the failed step. Session state remains in local user-secrets until Complete
  succeeds; use the same clone, PC, environment and cloud values.
- On a new PC, rerun step 1. If an old client secret cannot be retrieved, setup adds
  a credential without deleting the old one.
- Use `-Stage Check` to check files and tools without configuration changes. Add
  `-InstallPrerequisites` only when you want setup to install missing CLI/.NET tools.
- For SQL authentication instead of Entra-only, pass `-SqlAuthentication SqlAuth` to
  Cloud Prepare and provide the requested administrator and migration credentials.
  Do not convert an existing SQL server's authentication mode implicitly.
- The included workflows target development. Production requires separately reviewed
  parameters, workflow planning, environment protections and a customer-owned SQL
  administrator group.
