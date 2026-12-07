<#
Eye Protection build entry point.

Usage:
  .\build win      Build the portable Windows .exe and Setup.exe (if Inno Setup is installed)
  .\build linux    Build the Linux .deb package
  .\build all      Build both
  .\build release  Build both and publish a GitHub Release
#>
[CmdletBinding()]
param(
    [Parameter(Position = 0)]
    [ValidateSet('win', 'linux', 'all', 'release')]
    [string]$Target = 'all'
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
Set-Location $root

$project = Join-Path $root 'src\EyeProtection\EyeProtection.csproj'
$artifacts = Join-Path $root 'artifacts'

$versionFile = Join-Path $root 'VERSION'
if (-not (Test-Path $versionFile)) {
    throw 'Missing VERSION file at repo root.'
}
$version = (Get-Content -Raw $versionFile).Trim()
if ([string]::IsNullOrWhiteSpace($version)) {
    throw 'VERSION file is empty.'
}
if ($version -notmatch '^[0-9]+\.[0-9]+\.[0-9]+([.-][0-9A-Za-z.-]+)?$') {
    throw "VERSION must look like X.Y.Z (got: $version)."
}

if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) {
    throw 'The .NET SDK is required. Install .NET 10 from https://dotnet.microsoft.com/download.'
}

function Invoke-DotNet {
    param([string[]]$Arguments)

    & dotnet @Arguments
    if ($LASTEXITCODE -ne 0) {
        throw "dotnet $($Arguments -join ' ') failed with exit code $LASTEXITCODE."
    }
}

function Publish-App {
    param(
        [string]$Runtime,
        [string]$OutputDirectory
    )

    if (Test-Path $OutputDirectory) {
        Remove-Item -Recurse -Force $OutputDirectory
    }

    Write-Host "Publishing $Runtime..." -ForegroundColor Cyan
    Invoke-DotNet @(
        'publish', $project,
        '-c', 'Release',
        '-r', $Runtime,
        '--self-contained', 'true',
        '-p:PublishSingleFile=true',
        '-p:IncludeNativeLibrariesForSelfExtract=true',
        '-p:EnableCompressionInSingleFile=true',
        '-p:PublishTrimmed=false',
        '-p:DebugType=None',
        '-p:DebugSymbols=false',
        '-o', $OutputDirectory
    )
}

function Write-Utf8NoBom {
    param(
        [string]$Path,
        [string]$Content
    )

    $parent = Split-Path -Parent $Path
    if ($parent) {
        New-Item -ItemType Directory -Force -Path $parent | Out-Null
    }

    $encoding = New-Object System.Text.UTF8Encoding($false)
    [System.IO.File]::WriteAllText($Path, $Content, $encoding)
}

# Debian control files and Unix text files must end with a newline; dpkg
# rejects the package with "missing final newline" otherwise.
function Write-UnixText {
    param(
        [string]$Path,
        [string]$Content
    )

    $text = $Content -replace "`r`n", "`n"
    if (-not $text.EndsWith("`n")) {
        $text += "`n"
    }

    Write-Utf8NoBom -Path $Path -Content $text
}

function Find-Iscc {
    $command = Get-Command iscc.exe -ErrorAction SilentlyContinue
    if ($command) {
        return $command.Source
    }

    $candidates = @(
        "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe",
        "$env:ProgramFiles\Inno Setup 6\ISCC.exe",
        "${env:ProgramFiles(x86)}\Inno Setup 5\ISCC.exe",
        "$env:ProgramFiles\Inno Setup 5\ISCC.exe"
    )

    foreach ($candidate in $candidates) {
        if ($candidate -and (Test-Path $candidate)) {
            return $candidate
        }
    }

    return $null
}

function Build-Windows {
    $publishDirectory = Join-Path $artifacts '.publish\win-x64'
    $windowsDirectory = Join-Path $artifacts 'windows'

    Publish-App -Runtime 'win-x64' -OutputDirectory $publishDirectory

    if (Test-Path $windowsDirectory) {
        Remove-Item -Recurse -Force $windowsDirectory
    }
    New-Item -ItemType Directory -Force -Path $windowsDirectory | Out-Null

    $exeSource = Join-Path $publishDirectory 'eye_protection.exe'
    if (-not (Test-Path $exeSource)) {
        throw "Expected Windows executable was not produced: $exeSource"
    }

    $exeTarget = Join-Path $windowsDirectory 'eye_protection.exe'
    Copy-Item $exeSource $exeTarget -Force
    Copy-Item (Join-Path $root 'README.md') (Join-Path $windowsDirectory 'README.md') -Force
    Write-Host "Windows portable exe: $exeTarget" -ForegroundColor Green

    $iscc = Find-Iscc
    if ($iscc) {
        Write-Host "Building Windows installer with $iscc..." -ForegroundColor Cyan
        $script = Join-Path $root 'installer\windows\eye_protection.iss'
        & $iscc "/DMyAppVersion=$version" "/DSourceExe=$exeTarget" "/O$windowsDirectory" $script
        if ($LASTEXITCODE -ne 0) {
            throw "Inno Setup failed with exit code $LASTEXITCODE."
        }

        $setup = Join-Path $windowsDirectory "EyeProtection-$version-setup.exe"
        if (Test-Path $setup) {
            Write-Host "Windows installer: $setup" -ForegroundColor Green
        }
    }
    else {
        Write-Host 'Inno Setup was not found. The portable exe is ready; install Inno Setup 6 to build the setup exe.' -ForegroundColor Yellow
    }
}

function Build-Linux {
    $publishDirectory = Join-Path $artifacts '.publish\linux-x64'
    Publish-App -Runtime 'linux-x64' -OutputDirectory $publishDirectory

    $bash = Get-Command bash -ErrorAction SilentlyContinue
    if (-not $bash) {
        throw 'bash is required to package the Linux .deb (scripts/package-linux.sh).'
    }

    $env:ARTIFACTS = $artifacts
    $env:VERSION = $version
    & bash (Join-Path $root 'scripts/package-linux.sh')
    if ($LASTEXITCODE -ne 0) {
        throw "package-linux.sh failed with exit code $LASTEXITCODE."
    }
}

function Get-ReleaseAssets {
    $assets = @()
    $deb = Join-Path $artifacts "linux\eye-protection_${version}_amd64.deb"
    $portable = Join-Path $artifacts 'windows\eye_protection.exe'
    $setup = Join-Path $artifacts "windows\EyeProtection-$version-setup.exe"

    if (-not (Test-Path $deb)) {
        throw "Missing Linux package: $deb"
    }
    $assets += $deb

    if (-not (Test-Path $portable)) {
        throw "Missing Windows portable exe: $portable"
    }
    $assets += $portable

    if (Test-Path $setup) {
        $assets += $setup
    }
    else {
        Write-Host 'Windows Setup.exe not present (Inno Setup unavailable); releasing portable exe only.' -ForegroundColor Yellow
    }

    return $assets
}

function Publish-GitHubRelease {
    if (-not (Get-Command gh -ErrorAction SilentlyContinue)) {
        throw 'GitHub CLI (gh) is required for .\build release. Install from https://cli.github.com/ then run: gh auth login'
    }

    & gh auth status 2>$null
    if ($LASTEXITCODE -ne 0) {
        throw "GitHub CLI is not authenticated. Run: gh auth login -h github.com`nArtifacts are ready under $artifacts\; release was not published."
    }

    $tag = "v$version"
    $assets = @(Get-ReleaseAssets)
    $hasSetup = Test-Path (Join-Path $artifacts "windows\EyeProtection-$version-setup.exe")
    $setupNote = if ($hasSetup) {
        "- Windows installer: EyeProtection-$version-setup.exe"
    } else {
        '- Windows installer: not built (Inno Setup not available on this host)'
    }
    $notes = @"
Eye Protection $version

Artifacts:
- Linux: eye-protection_${version}_amd64.deb
- Windows portable: eye_protection.exe
$setupNote
"@

    $repo = $null
    $remote = (& git remote get-url origin 2>$null)
    if ($remote -match 'github\.com[:/]([^/]+)/([^/.]+)') {
        $repo = "$($Matches[1])/$($Matches[2])"
    }

    Write-Host "Publishing GitHub Release $tag$(if ($repo) { " to $repo" })..." -ForegroundColor Cyan

    $exists = $false
    if ($repo) {
        & gh release view $tag --repo $repo 2>$null | Out-Null
        $exists = ($LASTEXITCODE -eq 0)
    }
    else {
        & gh release view $tag 2>$null | Out-Null
        $exists = ($LASTEXITCODE -eq 0)
    }

    if ($exists) {
        Write-Host "Release $tag already exists; uploading/replacing assets..." -ForegroundColor Yellow
        $uploadArgs = @('release', 'upload', $tag, '--clobber') + $assets
        if ($repo) { $uploadArgs += @('--repo', $repo) }
        & gh @uploadArgs
        if ($LASTEXITCODE -ne 0) { throw "gh release upload failed with exit code $LASTEXITCODE." }

        $editArgs = @('release', 'edit', $tag, '--title', "Eye Protection $version", '--notes', $notes, '--latest')
        if ($repo) { $editArgs += @('--repo', $repo) }
        & gh @editArgs
        if ($LASTEXITCODE -ne 0) { throw "gh release edit failed with exit code $LASTEXITCODE." }
    }
    else {
        $createArgs = @('release', 'create', $tag, '--title', "Eye Protection $version", '--notes', $notes, '--latest') + $assets
        if ($repo) { $createArgs += @('--repo', $repo) }
        & gh @createArgs
        if ($LASTEXITCODE -ne 0) { throw "gh release create failed with exit code $LASTEXITCODE." }
    }

    if ($repo) {
        Write-Host "Release URL: https://github.com/$repo/releases/tag/$tag" -ForegroundColor Green
    }
}

Write-Host "Eye Protection $version" -ForegroundColor White

switch ($Target) {
    'win' { Build-Windows }
    'linux' { Build-Linux }
    'all' {
        Build-Windows
        Build-Linux
    }
    'release' {
        Build-Windows
        Build-Linux
        Publish-GitHubRelease
    }
}

Write-Host ''
Write-Host 'Build complete. Outputs are in the artifacts directory.' -ForegroundColor Green
