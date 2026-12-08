param([string] $Version = '1.0.0')

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
if ($Version -notmatch '^\d+\.\d+\.\d+$') {
    throw "Version '$Version' is invalid. Use a stable three-part version such as 1.0.0."
}

$repositoryRoot = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$publishRoot = Join-Path $repositoryRoot 'artifacts\publish\win-x64'
$installerRoot = Join-Path $repositoryRoot 'artifacts\installer'
$checksumRoot = Join-Path $repositoryRoot 'artifacts\checksums'
$installerPath = Join-Path $installerRoot "ChatOverlay-Setup-$Version-x64.exe"
$installerHashPath = Join-Path $checksumRoot "ChatOverlay-Setup-$Version-x64.exe.sha256"
$issPath = Join-Path $repositoryRoot 'installer\ChatOverlay.iss'
$iconPath = Join-Path $repositoryRoot 'assets\ChatOverlay.ico'

if (-not (Test-Path -LiteralPath $publishRoot -PathType Container)) {
    throw "Self-contained publish directory not found: $publishRoot. Run .\scripts\publish.ps1 -Version $Version first."
}
$publishedExe = Join-Path $publishRoot 'ChatOverlay.exe'
if (-not (Test-Path -LiteralPath $publishedExe -PathType Leaf)) {
    throw "Published ChatOverlay executable is missing: $publishedExe. Rerun the publish script."
}
$publishedVersion = (Get-Item -LiteralPath $publishedExe).VersionInfo.ProductVersion
if ($publishedVersion -ne $Version) {
    throw "Published product version '$publishedVersion' does not match requested installer version '$Version'."
}
if (Test-Path -LiteralPath $installerPath) {
    throw "Installer already exists: $installerPath. Move or remove only this generated artifact before building again."
}
if (Test-Path -LiteralPath $installerHashPath) {
    throw "Installer checksum already exists: $installerHashPath. Move or remove this generated checksum before building again."
}

$compilerCommand = Get-Command 'ISCC.exe' -ErrorAction SilentlyContinue
$compiler = if ($compilerCommand) { $compilerCommand.Source } else { $null }
if (-not $compiler) {
    $compilerCandidates = @(
        (Join-Path ${env:ProgramFiles(x86)} 'Inno Setup 7\ISCC.exe'),
        (Join-Path $env:ProgramFiles 'Inno Setup 7\ISCC.exe'),
        (Join-Path ${env:ProgramFiles(x86)} 'Inno Setup 6\ISCC.exe'),
        (Join-Path $env:ProgramFiles 'Inno Setup 6\ISCC.exe'),
        (Join-Path $env:LOCALAPPDATA 'Programs\Inno Setup 7\ISCC.exe'),
        (Join-Path $env:LOCALAPPDATA 'Programs\Inno Setup 6\ISCC.exe'))
    $compiler = $compilerCandidates | Where-Object { Test-Path -LiteralPath $_ -PathType Leaf } | Select-Object -First 1
}
if (-not $compiler) {
    throw @'
Inno Setup command-line compiler ISCC.exe was not found. The official current recommended release is Inno Setup 7.1.1 (x64).
Official download: https://jrsoftware.org/inno-setup/downloads
Official interactive winget command: winget install --id JRSoftware.InnoSetup.7 -e -s winget -i
Install it without elevating this build shell if the installer offers a per-user install, then rerun .\scripts\build-installer.ps1.
'@
}
if (-not (Test-Path -LiteralPath $issPath -PathType Leaf)) { throw "Installer definition not found: $issPath" }
if (-not (Test-Path -LiteralPath $iconPath -PathType Leaf)) { throw "Application icon not found: $iconPath" }

New-Item -ItemType Directory -Path $installerRoot -Force | Out-Null
New-Item -ItemType Directory -Path $checksumRoot -Force | Out-Null
$environmentNames = @('CHATOVERLAY_APP_VERSION', 'CHATOVERLAY_PUBLISH_DIR', 'CHATOVERLAY_INSTALLER_OUTPUT', 'CHATOVERLAY_ICON_PATH')
$previousEnvironment = @{}
foreach ($name in $environmentNames) { $previousEnvironment[$name] = [Environment]::GetEnvironmentVariable($name, 'Process') }
try {
    [Environment]::SetEnvironmentVariable('CHATOVERLAY_APP_VERSION', $Version, 'Process')
    [Environment]::SetEnvironmentVariable('CHATOVERLAY_PUBLISH_DIR', $publishRoot, 'Process')
    [Environment]::SetEnvironmentVariable('CHATOVERLAY_INSTALLER_OUTPUT', $installerRoot, 'Process')
    [Environment]::SetEnvironmentVariable('CHATOVERLAY_ICON_PATH', $iconPath, 'Process')
    & $compiler $issPath
    if ($LASTEXITCODE -ne 0) { throw "Inno Setup compiler failed with exit code $LASTEXITCODE." }
}
finally {
    foreach ($name in $environmentNames) {
        [Environment]::SetEnvironmentVariable($name, $previousEnvironment[$name], 'Process')
    }
}

if (-not (Test-Path -LiteralPath $installerPath -PathType Leaf)) {
    throw "Inno Setup returned success but the expected installer was not created: $installerPath"
}
$installerHash = (Get-FileHash -LiteralPath $installerPath -Algorithm SHA256).Hash.ToLowerInvariant()
[IO.File]::WriteAllText($installerHashPath, "$installerHash *$([IO.Path]::GetFileName($installerPath))`r`n", [Text.UTF8Encoding]::new($false))
Write-Host "Installer: $installerPath"
Write-Host "SHA-256:   $installerHash"
