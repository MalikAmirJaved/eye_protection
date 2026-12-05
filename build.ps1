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
    $debRoot = Join-Path $artifacts '.deb-root'
    $linuxDirectory = Join-Path $artifacts 'linux'

    Publish-App -Runtime 'linux-x64' -OutputDirectory $publishDirectory

    if (Test-Path $debRoot) {
        Remove-Item -Recurse -Force $debRoot
    }

    $appDirectory = Join-Path $debRoot 'usr\lib\eye-protection'
    $binDirectory = Join-Path $debRoot 'usr\bin'
    $applicationsDirectory = Join-Path $debRoot 'usr\share\applications'
    $scalableIconDirectory = Join-Path $debRoot 'usr\share\icons\hicolor\scalable\apps'
    $pngIconDirectory = Join-Path $debRoot 'usr\share\icons\hicolor\256x256\apps'
    $docDirectory = Join-Path $debRoot 'usr\share\doc\eye-protection'
    $controlDirectory = Join-Path $debRoot 'DEBIAN'

    foreach ($directory in @(
            $appDirectory, $binDirectory, $applicationsDirectory,
            $scalableIconDirectory, $pngIconDirectory, $docDirectory, $controlDirectory)) {
        New-Item -ItemType Directory -Force -Path $directory | Out-Null
    }

    Copy-Item (Join-Path $publishDirectory '*') $appDirectory -Recurse -Force

    if (-not (Test-Path (Join-Path $appDirectory 'eye_protection'))) {
        throw 'Expected Linux executable was not produced.'
    }

    $launcher = @'
#!/bin/sh
exec /usr/lib/eye-protection/eye_protection "$@"
'@
    Write-UnixText (Join-Path $binDirectory 'eye_protection') $launcher

    $desktopEntry = @'
[Desktop Entry]
Type=Application
Name=Eye Protection
Comment=Scheduled focus breaks with a locked screen
Exec=/usr/lib/eye-protection/eye_protection
Icon=eye-protection
Terminal=false
Categories=Utility;
Keywords=focus;break;eyes;screen;lock;
StartupNotify=false
'@
    Write-UnixText (Join-Path $applicationsDirectory 'eye-protection.desktop') $desktopEntry

    Copy-Item (Join-Path $root 'src\EyeProtection\Assets\eye_protection.svg') (Join-Path $scalableIconDirectory 'eye-protection.svg') -Force
    Copy-Item (Join-Path $root 'src\EyeProtection\Assets\icon.png') (Join-Path $pngIconDirectory 'eye-protection.png') -Force
    Copy-Item (Join-Path $root 'README.md') (Join-Path $docDirectory 'README.md') -Force
    Copy-Item (Join-Path $root 'LICENSE') (Join-Path $docDirectory 'copyright') -Force

    $installedKb = [Math]::Ceiling(
        ((Get-ChildItem $debRoot -Recurse -File | Measure-Object -Property Length -Sum).Sum) / 1024
    )

    $control = @"
Package: eye-protection
Version: $version
Section: utils
Priority: optional
Architecture: amd64
Maintainer: Eye Protection <maintainer@eye-protection.local>
Installed-Size: $installedKb
Depends: libc6 (>= 2.31), libstdc++6, libx11-6, libxrandr2, libxi6, libxcursor1, libxext6, libfontconfig1, libfreetype6, libice6, libsm6, libgl1, libegl1, libdbus-1-3, zlib1g
Description: Scheduled focus breaks with a locked screen
 Eye Protection shows a full-screen break at a configurable interval.
 During the break it blocks keyboard and mouse input on Windows and X11
 while leaving all running applications untouched.
"@
    Write-UnixText (Join-Path $controlDirectory 'control') $control

    $postinst = @'
#!/bin/sh
set -e

if command -v update-desktop-database >/dev/null 2>&1; then
    update-desktop-database -q /usr/share/applications || true
fi

if command -v gtk-update-icon-cache >/dev/null 2>&1; then
    gtk-update-icon-cache -q -t -f /usr/share/icons/hicolor || true
fi

exit 0
'@

    $postrm = @'
#!/bin/sh
set -e

if [ "$1" = "purge" ]; then
    for dir in /root/.config/autostart /home/*/.config/autostart; do
        if [ -d "$dir" ]; then
            rm -f "$dir/eye-protection.desktop"
        fi
    done
fi

if command -v update-desktop-database >/dev/null 2>&1; then
    update-desktop-database -q /usr/share/applications || true
fi

if command -v gtk-update-icon-cache >/dev/null 2>&1; then
    gtk-update-icon-cache -q -t -f /usr/share/icons/hicolor || true
fi

exit 0
'@

    Write-UnixText (Join-Path $controlDirectory 'postinst') $postinst
    Write-UnixText (Join-Path $controlDirectory 'postrm') $postrm

    $debPackerProject = Join-Path $root 'tools\DebPacker\DebPacker.csproj'
    Invoke-DotNet @('build', $debPackerProject, '-c', 'Release', '-v', 'quiet')

    $debPackerDll = Join-Path $root 'tools\DebPacker\bin\Release\net10.0\debpacker.dll'
    if (-not (Test-Path $debPackerDll)) {
        throw "DebPacker was not built: $debPackerDll"
    }

    New-Item -ItemType Directory -Force -Path $linuxDirectory | Out-Null
    $debPath = Join-Path $linuxDirectory "eye-protection_${version}_amd64.deb"

    & dotnet $debPackerDll $debRoot $debPath $version
    if ($LASTEXITCODE -ne 0) {
        throw "DebPacker failed with exit code $LASTEXITCODE."
    }

    Write-Host "Linux package: $debPath" -ForegroundColor Green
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
