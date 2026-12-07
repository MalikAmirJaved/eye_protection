<#
Eye Protection build entry point.

Usage:
  .\build win      Build the portable Windows .exe and Setup.exe (if Inno Setup is installed)
  .\build linux    Build the Linux .deb package
  .\build all      Build both
#>
[CmdletBinding()]
param(
    [Parameter(Position = 0)]
    [ValidateSet('win', 'linux', 'all')]
    [string]$Target = 'all'
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
Set-Location $root

$project = Join-Path $root 'src\EyeProtection\EyeProtection.csproj'
$artifacts = Join-Path $root 'artifacts'

[xml]$buildProps = Get-Content -Raw (Join-Path $root 'Directory.Build.props')
$version = [string]$buildProps.Project.PropertyGroup.Version
if ([string]::IsNullOrWhiteSpace($version)) {
    throw 'Could not read <Version> from Directory.Build.props.'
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

Write-Host "Eye Protection $version" -ForegroundColor White

switch ($Target) {
    'win' { Build-Windows }
    'linux' { Build-Linux }
    'all' {
        Build-Windows
        Build-Linux
    }
}

Write-Host ''
Write-Host 'Build complete. Outputs are in the artifacts directory.' -ForegroundColor Green
