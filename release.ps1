#Requires -Version 7
<#
.SYNOPSIS
    Builds CrimeCity, packages it with Velopack and publishes it as a GitHub release, which every installed copy then downloads.

.DESCRIPTION
    Run it from anywhere: pwsh ./release.ps1, or with notes: pwsh ./release.ps1 -Notes "Footsteps on grass."

    It refuses to release uncommitted work, so every release is a commit you can go back to. It pushes the current branch, builds a self-contained copy that needs nothing installed, packages it against the previous release so installed copies download only what changed, and uploads it as a published release tagged with the version.

    Each release uploads its full package, which Velopack needs to see an update at all, and its delta. The previous full package, which the delta is worked out against, comes from a local cache when it's still the file GitHub has, so nothing is downloaded. The downloads for new players, the installer and the portable zip, are only built for the first release or with -Downloads, since an older one installs or unzips its version and the game then updates itself.

    The repository address is read from GameUpdater.cs, so the game and this script can't point at different places.

.PARAMETER Version
    The version to release, such as 0.2.0. Left out, it's the last release's version with the last number raised by one, or 0.1.0 for the first release.

.PARAMETER Notes
    Release notes, in Markdown. They show on the release page.

.PARAMETER DryRun
    Builds and packages, then stops before pushing or uploading anything, leaving the packages in the work folder to look at. Uncommitted changes are allowed.

.PARAMETER KeepWork
    Leaves the work folder in place after a real release, instead of deleting it to free the space.

.PARAMETER Downloads
    Also builds and uploads the downloads for new players: the installer, and the portable zip that runs from any folder it's unzipped to. Each is about as big as the full package. Worth it before sending the links to someone new, so they get the latest version directly rather than an older one that then updates. -Installer is another name for it.
#>
[CmdletBinding()]
param(
    [string]$Version,
    [string]$Notes = '',
    [switch]$DryRun,
    [switch]$KeepWork,
    [Alias('Installer')]
    [switch]$Downloads
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

$Root = $PSScriptRoot
$ProjectDir = Join-Path $Root 'CrimeCity'
$Project = Join-Path $ProjectDir 'CrimeCity.csproj'
$Work = Join-Path ([IO.Path]::GetTempPath()) 'CrimeCity-release'
$PublishDir = Join-Path $Work 'publish'
$ReleasesDir = Join-Path $Work 'releases'
# The last released full package, kept so the next release doesn't download it again to compare against. Outside the repository, beside the other per-user data.
$Cache = Join-Path $env:LOCALAPPDATA 'CrimeCity-release-cache'
$InstallerName = 'CrimeCity-win-Setup.exe'
$PortableName = 'CrimeCity-win-Portable.zip'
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

# Puts the cached full package of release $Tag in $Destination if it's the very file GitHub has, judged by the SHA-256 that release's feed lists for it. True if it did.
function Copy-CachedPackage([string]$Tag, [string]$Destination) {
    $feed = gh release download $Tag --repo $RepoName --pattern 'releases.win.json' --output - 2> $null
    if ($LASTEXITCODE -ne 0 -or -not $feed) { return $false }
    $full = (($feed -join "`n") | ConvertFrom-Json).Assets |
        Where-Object Type -eq 'Full' |
        Sort-Object { [version]$_.Version } -Descending |
        Select-Object -First 1
    if (-not $full) { return $false }
    $cached = Join-Path $Cache $full.FileName
    if (-not (Test-Path $cached) -or (Get-FileHash $cached -Algorithm SHA256).Hash -ne $full.SHA256) { return $false }
    Copy-Item $cached $Destination
    Write-Host "Comparing against the cached $($full.FileName), which matches the one on GitHub."
    return $true
}

# One source of truth for where updates live: the constant the game itself uses.
$updaterSource = Get-Content (Join-Path $ProjectDir 'Core/Updating/GameUpdater.cs') -Raw
if ($updaterSource -notmatch 'RepoUrl\s*=\s*"(https://github\.com/([^/"]+)/([^/"]+))"') {
    throw 'Could not find RepoUrl in GameUpdater.cs.'
}
$RepoUrl = $Matches[1]
$RepoName = "$($Matches[2])/$($Matches[3])"

# One run at a time: every run uses the same work folder and starts by emptying it, so a second run would delete the first one's packages mid-upload. Windows releases the lock when the process ends, however it ends, and a lock left by a run that crashed counts as free.
$lock = [System.Threading.Mutex]::new($false, 'Local\CrimeCity-release')
try {
    if (-not $lock.WaitOne(0)) { throw 'Another release or dry run is already running; wait for it to finish.' }
}
catch [System.Threading.AbandonedMutexException] {
}

Push-Location $Root
try {
    # Uncommitted work would ship in a release that matches no commit, so a real release needs a clean tree.
    $dirty = git status --porcelain
    if ($LASTEXITCODE -ne 0) { throw 'This folder is not a git repository.' }
    if ($dirty -and -not $DryRun) {
        throw "There are uncommitted changes. Commit them first, or use -DryRun to try a build.`n$($dirty -join "`n")"
    }

    # GitHub is read even on a dry run, which changes nothing there, so the dry run takes the same path as a release up to the push: the version, the cached package and the installer.
    $token = gh auth token 2> $null
    $signedIn = $LASTEXITCODE -eq 0 -and $token
    if (-not $signedIn -and -not $DryRun) { throw 'The GitHub CLI is not signed in. Run: gh auth login' }
    $repoExists = $false
    if ($signedIn) {
        gh repo view $RepoName --json name *> $null
        $repoExists = $LASTEXITCODE -eq 0
    }

    # The latest release, which the new one is compared against and numbered after.
    $latest = $null
    if ($repoExists) {
        $latest = gh release view --repo $RepoName --json tagName --jq .tagName 2> $null
        if ($LASTEXITCODE -ne 0) { $latest = $null }
    }

    # The version: given, or the latest release's with its last number raised by one.
    if (-not $Version) {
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
        # Native AOT links with Visual Studio's C++ tools, which it finds through vswhere.exe. That lives in the Visual Studio Installer folder, which isn't on the path by default.
        $vsInstaller = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio\Installer'
        if (-not (Get-Command vswhere.exe -ErrorAction SilentlyContinue) -and (Test-Path (Join-Path $vsInstaller 'vswhere.exe'))) {
            $env:PATH = "$vsInstaller;$env:PATH"
        }
        Invoke-Native dotnet publish $Project -c Release -r win-x64 "-p:Version=$Version" -o $PublishDir --nologo

        # The previous release's full package is what the new one is compared against, so installed copies download only the difference; the first release has none. It's the package this machine built last time, so the cached copy is used when it matches, and it's only fetched from GitHub when it doesn't.
        if ($latest -and -not (Copy-CachedPackage $latest $ReleasesDir)) {
            Write-Host 'Fetching the previous release to compare against.'
            & dotnet vpk download github --repoUrl $RepoUrl --token $token -o $ReleasesDir
            if ($LASTEXITCODE -ne 0) { Write-Warning 'No previous release could be fetched, so this one carries no delta and installed copies download it whole.' }
        }

        $packArgs = @('vpk', 'pack', '--packId', 'CrimeCity', '--packVersion', $Version, '--packDir', $PublishDir,
            '--mainExe', 'CrimeCity.exe', '--packTitle', 'CrimeCity', '--icon', (Join-Path $ProjectDir 'Icon.ico'),
            '--outputDir', $ReleasesDir, '--runtime', 'win-x64', '--delta', 'BestSize')
        # Someone new needs the installer or the portable zip, so the first release always has them; after that, only when asked. vpk builds both unless told to skip one, and refuses to skip both, so they're always built, a few seconds' work, and kept out of the upload afterwards when not wanted.
        if ($Notes) {
            $notesFile = Join-Path $Work 'notes.md'
            Set-Content -Path $notesFile -Value $Notes -Encoding utf8
            $packArgs += @('--releaseNotes', $notesFile)
        }
        Write-Host 'Packaging.'
        Invoke-Native dotnet @packArgs

        # vpk upload sends exactly the files listed in assets.win.json, so leaving the new-player downloads out means taking them off that list as well as deleting them.
        if ($latest -and -not $Downloads) {
            $assetsFile = Join-Path $ReleasesDir 'assets.win.json'
            $assets = @(Get-Content $assetsFile -Raw | ConvertFrom-Json | Where-Object Type -notin 'Installer', 'Portable')
            ConvertTo-Json -InputObject $assets -Compress | Set-Content $assetsFile -NoNewline -Encoding utf8
            Remove-Item (Join-Path $ReleasesDir $InstallerName), (Join-Path $ReleasesDir $PortableName)
        }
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

    # This release's full package replaces the cached one, for the next release to compare against.
    New-Item -ItemType Directory -Force -Path $Cache | Out-Null
    Get-ChildItem $Cache -Filter *.nupkg | Remove-Item -Force
    Move-Item (Join-Path $ReleasesDir "CrimeCity-$Version-full.nupkg") $Cache

    Write-Host ''
    Write-Host "Released CrimeCity $Version. Installed copies pick it up the next time they start."
    # The newest release that has each download for new players; GitHub lists releases newest first. An older one still works: it installs or unzips its version, which then updates itself.
    $releases = gh api "repos/$RepoName/releases" | ConvertFrom-Json
    foreach ($download in @(@{ Name = $InstallerName; What = 'the installer' }, @{ Name = $PortableName; What = 'the portable zip, to unzip into any writable folder and run CrimeCity.exe from' })) {
        $newest = $releases | Where-Object { $_.assets.name -contains $download.Name } | Select-Object -First 1
        if (-not $newest) { continue }
        Write-Host "For someone who doesn't have it yet, $($download.What):"
        Write-Host "$RepoUrl/releases/download/$($newest.tag_name)/$($download.Name)"
        if ($newest.tag_name -ne $tag) {
            Write-Host "That's $($newest.tag_name), which updates itself when first started. -Downloads publishes newer ones."
        }
    }
}
finally {
    Pop-Location
    $lock.ReleaseMutex()
    $lock.Dispose()
    if (-not $DryRun -and -not $KeepWork -and (Test-Path $Work)) {
        Remove-Item $Work -Recurse -Force -ErrorAction SilentlyContinue
    }
}
