#Requires -Version 7
<#
.SYNOPSIS
    Builds CrimeCity, packages it with Velopack and publishes it as a GitHub release, which every installed copy then downloads.

.DESCRIPTION
    Run it from anywhere: pwsh ./release.ps1, or with notes: pwsh ./release.ps1 -Notes "Footsteps on grass."

    It refuses to release uncommitted work, so every release is a commit you can go back to. It pushes the current branch, builds a self-contained copy that needs nothing installed, packages it against the previous release so installed copies download only what changed, and uploads it as a published release tagged with the version.

    The repository address is read from GameUpdater.cs, so the game and this script can't point at different places.

.PARAMETER Version
    The version to release, such as 0.2.0. Left out, it's the last release's version with the last number raised by one, or 0.1.0 for the first release.

.PARAMETER Notes
    Release notes, in Markdown. They show on the release page.

.PARAMETER DryRun
    Builds and packages, then stops before pushing or uploading anything, leaving the packages in the work folder to look at. Uncommitted changes are allowed.

.PARAMETER KeepWork
    Leaves the work folder in place after a real release, instead of deleting it to free the space.
#>
[CmdletBinding()]
param(
    [string]$Version,
    [string]$Notes = '',
    [switch]$DryRun,
    [switch]$KeepWork
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

$Root = $PSScriptRoot
$ProjectDir = Join-Path $Root 'CrimeCity'
$Project = Join-Path $ProjectDir 'CrimeCity.csproj'
$Work = Join-Path ([IO.Path]::GetTempPath()) 'CrimeCity-release'
$PublishDir = Join-Path $Work 'publish'
$ReleasesDir = Join-Path $Work 'releases'
# A self-contained build, its package, the installer and the previous release's package together come to a few hundred megabytes.
$MinimumFreeBytes = 1GB

# Runs a program and stops the script if it fails. PowerShell otherwise carries on after a failed program as if nothing happened.
# A plain function on purpose: one with declared parameters would take arguments such as "-c Release" as its own and refuse them.
function Invoke-Native {
    $program = $args[0]
    $arguments = @($args | Select-Object -Skip 1)
    & $program @arguments
    if ($LASTEXITCODE -ne 0) {
        # Only the program and its subcommand, never the rest: the upload's arguments include the GitHub token.
        throw "$program $(($arguments | Select-Object -First 2) -join ' ') failed with exit code $LASTEXITCODE."
    }
}

function Confirm-Choice([string]$Question) {
    (Read-Host "$Question [y/N]") -match '^(y|yes)$'
}

# One source of truth for where updates live: the constant the game itself uses.
$updaterSource = Get-Content (Join-Path $ProjectDir 'Core/Updating/GameUpdater.cs') -Raw
if ($updaterSource -notmatch 'RepoUrl\s*=\s*"(https://github\.com/([^/"]+)/([^/"]+))"') {
    throw 'Could not find RepoUrl in GameUpdater.cs.'
}
$RepoUrl = $Matches[1]
$RepoName = "$($Matches[2])/$($Matches[3])"

Push-Location $Root
try {
    # Uncommitted work would ship in a release that matches no commit, so a real release needs a clean tree.
    $dirty = git status --porcelain
    if ($LASTEXITCODE -ne 0) { throw 'This folder is not a git repository.' }
    if ($dirty -and -not $DryRun) {
        throw "There are uncommitted changes. Commit them first, or use -DryRun to try a build.`n$($dirty -join "`n")"
    }

    $token = $null
    $repoExists = $false
    if (-not $DryRun) {
        $token = gh auth token
        if ($LASTEXITCODE -ne 0 -or -not $token) { throw 'The GitHub CLI is not signed in. Run: gh auth login' }
        gh repo view $RepoName --json name *> $null
        $repoExists = $LASTEXITCODE -eq 0
    }

    # The version: given, or the latest release's with its last number raised by one.
    if (-not $Version) {
        $latest = $null
        if ($repoExists) {
            $latest = gh release view --repo $RepoName --json tagName --jq .tagName 2> $null
            if ($LASTEXITCODE -ne 0) { $latest = $null }
        }
        if ($latest -match '^v?(\d+)\.(\d+)\.(\d+)$') {
            $Version = "$($Matches[1]).$($Matches[2]).$([int]$Matches[3] + 1)"
        }
        else {
            $Version = '0.1.0'
        }
    }
    if ($Version -notmatch '^\d+\.\d+\.\d+$') { throw "The version '$Version' isn't three numbers, such as 0.2.0." }
    $tag = "v$Version"
    if ($repoExists) {
        gh release view $tag --repo $RepoName *> $null
        if ($LASTEXITCODE -eq 0) { throw "Release $tag already exists." }
    }
    Write-Host "Releasing CrimeCity $Version to $RepoUrl$(if ($DryRun) { ' (dry run)' })."

    $drive = [IO.DriveInfo]::new([IO.Path]::GetPathRoot($Work))
    if ($drive.AvailableFreeSpace -lt $MinimumFreeBytes) {
        throw "Only $([math]::Round($drive.AvailableFreeSpace / 1MB)) MB free on $($drive.Name); a release needs about $($MinimumFreeBytes / 1MB) MB."
    }

    # A public repository shows every commit's author email. Offer the chance to stop if it's a real address.
    if (-not $DryRun) {
        $email = git config user.email
        if ($email -and $email -notlike '*@users.noreply.github.com' -and -not (Confirm-Choice "Commits in this public repository show your email address, $email. Release anyway?")) {
            throw 'Stopped. To hide it, set a noreply address for this repository: git config user.email "<id>+<login>@users.noreply.github.com", found under GitHub settings, Emails, then amend or recommit.'
        }
    }

    if (Test-Path $Work) { Remove-Item $Work -Recurse -Force }
    New-Item -ItemType Directory -Path $PublishDir, $ReleasesDir | Out-Null

    Write-Host 'Building.'
    Push-Location $ProjectDir
    try {
        Invoke-Native dotnet tool restore
        Invoke-Native dotnet publish $Project -c Release -r win-x64 --self-contained true "-p:Version=$Version" -o $PublishDir --nologo

        # The previous release's full package is what the new one is compared against, so installed copies download only the difference. The first release has none.
        if ($repoExists) {
            Write-Host 'Fetching the previous release to compare against.'
            & dotnet vpk download github --repoUrl $RepoUrl --token $token -o $ReleasesDir
            if ($LASTEXITCODE -ne 0) { Write-Warning 'No previous release could be fetched, so this one carries no delta and installed copies download it whole.' }
        }

        $packArgs = @('vpk', 'pack', '--packId', 'CrimeCity', '--packVersion', $Version, '--packDir', $PublishDir,
            '--mainExe', 'CrimeCity.exe', '--packTitle', 'CrimeCity', '--icon', (Join-Path $ProjectDir 'Icon.ico'),
            '--outputDir', $ReleasesDir, '--noPortable', '--runtime', 'win-x64')
        if ($Notes) {
            $notesFile = Join-Path $Work 'notes.md'
            Set-Content -Path $notesFile -Value $Notes -Encoding utf8
            $packArgs += @('--releaseNotes', $notesFile)
        }
        Write-Host 'Packaging.'
        Invoke-Native dotnet @packArgs
    }
    finally {
        Pop-Location
    }

    if ($DryRun) {
        Write-Host "Dry run finished. The packages are in ${ReleasesDir}:"
        Get-ChildItem $ReleasesDir | ForEach-Object { Write-Host ("  {0}, {1:N1} MB" -f $_.Name, ($_.Length / 1MB)) }
        return
    }

    # The release's tag points at a commit, which has to be on GitHub first.
    if (-not $repoExists) {
        if (-not (Confirm-Choice "$RepoName doesn't exist yet. Create it as a public repository and push this code to it?")) {
            throw 'Stopped before creating the repository.'
        }
        Invoke-Native gh repo create $RepoName --public --source $Root --remote origin --push
    }
    else {
        Invoke-Native git push origin HEAD
    }
    $commit = (git rev-parse HEAD).Trim()

    Write-Host 'Uploading.'
    Push-Location $ProjectDir
    try {
        Invoke-Native dotnet vpk upload github --repoUrl $RepoUrl --token $token -o $ReleasesDir --publish --releaseName "CrimeCity $Version" --tag $tag --targetCommitish $commit
    }
    finally {
        Pop-Location
    }
    git fetch --tags origin --quiet

    Write-Host ''
    Write-Host "Released CrimeCity $Version. Installed copies pick it up the next time they start."
    Write-Host "For someone who doesn't have it yet: $RepoUrl/releases/latest/download/CrimeCity-win-Setup.exe"
}
finally {
    Pop-Location
    if (-not $DryRun -and -not $KeepWork -and (Test-Path $Work)) {
        Remove-Item $Work -Recurse -Force -ErrorAction SilentlyContinue
    }
}
