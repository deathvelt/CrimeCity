#Requires -Version 7
<#
.SYNOPSIS
    Builds CrimeCity, packages it with Velopack and publishes it as a GitHub release, which every installed copy then downloads.

.DESCRIPTION
    Run it from anywhere: pwsh ./release.ps1, or with notes: pwsh ./release.ps1 -Notes "Footsteps on grass."

    It refuses to release uncommitted work, so every release is a commit you can go back to. It pushes the current branch, builds a self-contained copy that needs nothing installed, packages it against the previous release so installed copies download only what changed, and uploads it as a published release tagged with the version.

    Each release uploads its full package, which Velopack needs to see an update at all, and its delta. The previous full package, which the delta is worked out against, comes from a local cache when it's still the file GitHub has, so nothing is downloaded. The downloads for new players, the installer and the portable zip, are only built for the first release or when asked for with -Installer, -Portable or -Downloads, since an older one installs or unzips its version and the game then updates itself.

    -RollbackTo puts players back on an older version by publishing that version's build as the next version, so it reaches them as an ordinary update and later releases carry on from it. Version numbers only ever go up: reusing one could let a player reinstall the build they already had from their own disk.

    The repository address is read from GameUpdater.cs, so the game and this script can't point at different places.

.PARAMETER Version
    The version to release, such as 0.2.0. Left out, it's the last release's version with the last number raised by one, or 0.1.0 for the first release.

.PARAMETER Notes
    Release notes, in Markdown. They show on the release page.

.PARAMETER DryRun
    Builds and packages, then stops before pushing or uploading anything, leaving the packages in the work folder to look at. Uncommitted changes are allowed.

.PARAMETER KeepWork
    Leaves the work folder in place after a real release, instead of deleting it to free the space.

.PARAMETER Installer
    Also uploads the installer for new players, about as big as the full package.

.PARAMETER Portable
    Also uploads the portable zip for new players, which runs from any folder it's unzipped to, about as big as the full package.

.PARAMETER Downloads
    Both -Installer and -Portable.

.PARAMETER RollbackTo
    A released version, such as 0.1.3, to put players back on. Its build is published as the next version, with notes saying so unless -Notes gives others. Without -RestoreCode it's built from that version's tag in a temporary folder, and your code is left as it is.

.PARAMETER RestoreCode
    With -RollbackTo, also restores the game's folders, CrimeCity and CrimeCity.Shared, to that version in a new commit, which is what's released, so later work carries on from it. The release tooling and docs are left as they are, and history isn't rewritten. Not available on a dry run, since it commits.

.PARAMETER NonInteractive
    For running from the releaser window: a question the script would ask in a terminal is answered no, with what to do written out instead.
#>
[CmdletBinding()]
param(
    [string]$Version,
    [string]$Notes = '',
    [switch]$DryRun,
    [switch]$KeepWork,
    [switch]$Installer,
    [switch]$Portable,
    [switch]$Downloads,
    [string]$RollbackTo,
    [switch]$RestoreCode,
    [switch]$NonInteractive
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
    if ($NonInteractive) {
        Write-Host "$Question Answering no, since this run can't ask; run release.ps1 in a terminal to answer it."
        return $false
    }
    (Read-Host "$Question [y/N]") -match '^(y|yes)$'
}

# A tag such as v0.1.3 as a version, or null for one that isn't three numbers.
function ConvertTo-Version([string]$Tag) {
    if ($Tag -match '^v?(\d+\.\d+\.\d+)$') { [version]$Matches[1] } else { $null }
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
$worktree = $null
try {
    if ($RestoreCode -and -not $RollbackTo) { throw '-RestoreCode goes with -RollbackTo.' }
    if ($RestoreCode -and $DryRun) { throw "-RestoreCode commits, so it can't be part of a dry run. Dry-run the rollback without it to try the build." }
    if ($RollbackTo -and $RollbackTo -notmatch '^\d+\.\d+\.\d+$') { throw "The version '$RollbackTo' isn't three numbers, such as 0.1.3." }

    # Uncommitted work would ship in a release that matches no commit, so a real release needs a clean tree. A rollback that builds from the old version's tag doesn't use the working tree at all.
    $dirty = git status --porcelain
    if ($LASTEXITCODE -ne 0) { throw 'This folder is not a git repository.' }
    $buildsFromTag = $RollbackTo -and -not $RestoreCode
    if ($dirty -and -not $DryRun -and -not $buildsFromTag) {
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

    # The latest release, which the new one's delta is worked out against, and every release, since a new version has to be above all of them.
    $latest = $null
    $releaseList = @()
    if ($repoExists) {
        $latest = gh release view --repo $RepoName --json tagName --jq .tagName 2> $null
        if ($LASTEXITCODE -ne 0) { $latest = $null }
        $releaseList = @(gh release list --repo $RepoName --limit 100 --json tagName,isDraft | ConvertFrom-Json)
    }
    $highest = $releaseList | Where-Object { -not $_.isDraft } | ForEach-Object { ConvertTo-Version $_.tagName } | Where-Object { $_ } | Sort-Object -Descending | Select-Object -First 1

    # The version: given, or the highest release's with its last number raised by one. Never at or below a published release, since players only move to higher numbers, and a number they've already had could be reinstalled from their own disk.
    if (-not $Version) {
        $Version = if ($highest) { "$($highest.Major).$($highest.Minor).$($highest.Build + 1)" } else { '0.1.0' }
    }
    if ($Version -notmatch '^\d+\.\d+\.\d+$') { throw "The version '$Version' isn't three numbers, such as 0.2.0." }
    if ($highest -and [version]$Version -le $highest) { throw "The version has to be above v$highest, the highest released so far." }
    $tag = "v$Version"
    # A draft under this tag is what an interrupted upload leaves behind; it's replaced. A published one is never touched.
    $existing = $releaseList | Where-Object tagName -eq $tag
    if ($existing -and $existing.isDraft -and -not $DryRun) {
        Write-Host "Deleting the unfinished draft of $tag left by an interrupted upload."
        Invoke-Native gh release delete $tag --repo $RepoName --yes
    }
    elseif ($existing -and -not $existing.isDraft) {
        throw "Release $tag already exists."
    }

    # A rollback builds the old version's code, either restored into this repository in a commit, or checked out from its tag beside it, at the same depth so the relative path to Spear still works.
    $buildProject = $Project
    $commit = $null
    if ($RollbackTo) {
        $rollbackTag = "v$RollbackTo"
        if ($repoExists) { git fetch --tags origin --quiet 2> $null }
        $rollbackCommit = git rev-parse --verify --quiet "$rollbackTag^{commit}"
        if ($LASTEXITCODE -ne 0 -or -not $rollbackCommit) { throw "There's no tag $rollbackTag to roll back to." }
        if (-not $Notes) { $Notes = "Rolls back to version $RollbackTo." }
        if ($RestoreCode) {
            Write-Host "Restoring the game's code to $rollbackTag."
            Invoke-Native git restore "--source=$rollbackTag" --staged --worktree -- CrimeCity CrimeCity.Shared
            if (git status --porcelain) {
                $message = Join-Path ([IO.Path]::GetTempPath()) 'CrimeCity-restore-message.txt'
                Set-Content $message "The game's code is restored to version $RollbackTo, which is released as $Version.`n`nCrimeCity and CrimeCity.Shared are as they were at $rollbackTag; the release tooling and docs are unchanged." -Encoding utf8
                Invoke-Native git commit --quiet -F $message
                Remove-Item $message
            }
            else {
                Write-Host "The game's code already matches $rollbackTag."
            }
        }
        else {
            $worktree = Join-Path (Split-Path $Root -Parent) '.CrimeCity-rollback-build'
            if (Test-Path $worktree) {
                git worktree remove --force $worktree 2> $null
                Remove-Item $worktree -Recurse -Force -ErrorAction SilentlyContinue
            }
            Invoke-Native git worktree add --detach --quiet $worktree $rollbackTag
            $buildProject = Join-Path $worktree 'CrimeCity\CrimeCity.csproj'
            $commit = $rollbackCommit.Trim()
        }
        Write-Host "Rolling players back to $RollbackTo, released as $Version."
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
        Invoke-Native dotnet publish $buildProject -c Release -r win-x64 "-p:Version=$Version" -o $PublishDir --nologo

        # The previous release's full package is what the new one is compared against, so installed copies download only the difference; the first release has none. It's the package this machine built last time, so the cached copy is used when it matches, and it's only fetched from GitHub when it doesn't.
        if ($latest -and -not (Copy-CachedPackage $latest $ReleasesDir)) {
            Write-Host 'Fetching the previous release to compare against.'
            & dotnet vpk download github --repoUrl $RepoUrl --token $token -o $ReleasesDir
            if ($LASTEXITCODE -ne 0) { Write-Warning 'No previous release could be fetched, so this one carries no delta and installed copies download it whole.' }
        }

        $packArgs = @('vpk', 'pack', '--packId', 'CrimeCity', '--packVersion', $Version, '--packDir', $PublishDir,
            '--mainExe', 'CrimeCity.exe', '--packTitle', 'CrimeCity', '--icon', (Join-Path $ProjectDir 'Icon.ico'),
            '--outputDir', $ReleasesDir, '--runtime', 'win-x64', '--delta', 'BestSize')
        # Someone new needs the installer or the portable zip, so the first release always has both; after that, each only when asked for. vpk builds both unless told to skip one, and refuses to skip both, so they're always built, a few seconds' work, and kept out of the upload afterwards when not wanted.
        if ($Notes) {
            $notesFile = Join-Path $Work 'notes.md'
            Set-Content -Path $notesFile -Value $Notes -Encoding utf8
            $packArgs += @('--releaseNotes', $notesFile)
        }
        Write-Host 'Packaging.'
        Invoke-Native dotnet @packArgs

        # vpk upload sends exactly the files listed in assets.win.json, so leaving a download out means taking it off that list as well as deleting it.
        $leaveOut = @()
        if ($latest -and -not ($Installer -or $Downloads)) { $leaveOut += @{ Type = 'Installer'; File = $InstallerName } }
        if ($latest -and -not ($Portable -or $Downloads)) { $leaveOut += @{ Type = 'Portable'; File = $PortableName } }
        if ($leaveOut) {
            $assetsFile = Join-Path $ReleasesDir 'assets.win.json'
            $types = $leaveOut | ForEach-Object { $_.Type }
            $assets = @(Get-Content $assetsFile -Raw | ConvertFrom-Json | Where-Object Type -notin $types)
            ConvertTo-Json -InputObject $assets -Compress | Set-Content $assetsFile -NoNewline -Encoding utf8
            $leaveOut | ForEach-Object { Remove-Item (Join-Path $ReleasesDir $_.File) }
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

    # The release's tag points at a commit, which has to be on GitHub first. A rollback built from an old tag points at that tag's commit, which already is.
    if (-not $repoExists) {
        if (-not (Confirm-Choice "$RepoName doesn't exist yet. Create it as a public repository and push this code to it?")) {
            throw 'Stopped before creating the repository.'
        }
        Invoke-Native gh repo create $RepoName --public --source $Root --remote origin --push
    }
    elseif (-not $commit) {
        Invoke-Native git push origin HEAD
    }
    if (-not $commit) { $commit = (git rev-parse HEAD).Trim() }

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
            Write-Host "That's $($newest.tag_name), which updates itself when first started. -Installer, -Portable or -Downloads publish newer ones."
        }
    }
}
finally {
    Pop-Location
    if ($worktree -and (Test-Path $worktree)) {
        git -C $Root worktree remove --force $worktree 2> $null
        Remove-Item $worktree -Recurse -Force -ErrorAction SilentlyContinue
        git -C $Root worktree prune
    }
    $lock.ReleaseMutex()
    $lock.Dispose()
    if (-not $DryRun -and -not $KeepWork -and (Test-Path $Work)) {
        Remove-Item $Work -Recurse -Force -ErrorAction SilentlyContinue
    }
}
