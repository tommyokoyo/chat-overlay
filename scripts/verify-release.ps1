param([string] $Version = '1.0.0')

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
if ($Version -notmatch '^\d+\.\d+\.\d+$') {
    throw "Version '$Version' is invalid. Use a stable three-part version such as 1.0.0."
}

$repositoryRoot = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$publishRoot = Join-Path $repositoryRoot 'artifacts\publish\win-x64'
$checksumRoot = Join-Path $repositoryRoot 'artifacts\checksums'
$publishManifest = Join-Path $checksumRoot "ChatOverlay-Publish-$Version-win-x64.sha256"
$installerPath = Join-Path $repositoryRoot "artifacts\installer\ChatOverlay-Setup-$Version-x64.exe"
$installerManifest = Join-Path $checksumRoot "ChatOverlay-Setup-$Version-x64.exe.sha256"
$iconPath = Join-Path $repositoryRoot 'assets\ChatOverlay.ico'

foreach ($required in @(
    $publishRoot,
    (Join-Path $publishRoot 'ChatOverlay.exe'),
    $publishManifest,
    $installerPath,
    $installerManifest,
    $iconPath)) {
    if (-not (Test-Path -LiteralPath $required)) {
        throw "Required release artifact is missing: $required. Run the publish and installer scripts first."
    }
}

function Get-PeMachine {
    param([Parameter(Mandatory)][string] $Path)
    $stream = [IO.File]::OpenRead($Path)
    try {
        $reader = [IO.BinaryReader]::new($stream)
        if ($reader.ReadUInt16() -ne 0x5A4D) { throw "Not a Windows PE file: $Path" }
        $stream.Position = 0x3c
        $peOffset = $reader.ReadInt32()
        if ($peOffset -lt 64 -or $peOffset -gt ($stream.Length - 6)) { throw "Invalid PE header offset: $Path" }
        $stream.Position = $peOffset
        if ($reader.ReadUInt32() -ne 0x00004550) { throw "Invalid PE signature: $Path" }
        return $reader.ReadUInt16()
    }
    finally { $stream.Dispose() }
}

function Verify-FileManifest {
    param(
        [Parameter(Mandatory)][string] $Root,
        [Parameter(Mandatory)][string] $ManifestPath)
    $rootFull = [IO.Path]::GetFullPath($Root).TrimEnd([IO.Path]::DirectorySeparatorChar)
    $lines = @(Get-Content -LiteralPath $ManifestPath | Where-Object { -not [string]::IsNullOrWhiteSpace($_) })
    if ($lines.Count -eq 0) { throw "Checksum manifest is empty: $ManifestPath" }
    $seen = [Collections.Generic.HashSet[string]]::new([StringComparer]::OrdinalIgnoreCase)
    foreach ($line in $lines) {
        if ($line -notmatch '^([0-9A-Fa-f]{64}) \*(.+)$') { throw "Malformed checksum manifest line: $line" }
        $expectedHash = $Matches[1].ToLowerInvariant()
        $relativePath = $Matches[2].Replace('/', [IO.Path]::DirectorySeparatorChar)
        $fullPath = [IO.Path]::GetFullPath((Join-Path $rootFull $relativePath))
        if (-not $fullPath.StartsWith($rootFull + [IO.Path]::DirectorySeparatorChar, [StringComparison]::OrdinalIgnoreCase)) {
            throw "Checksum entry escapes the published directory: $relativePath"
        }
        if (-not $seen.Add($relativePath)) { throw "Duplicate checksum entry: $relativePath" }
        if (-not (Test-Path -LiteralPath $fullPath -PathType Leaf)) { throw "Manifest file is missing: $relativePath" }
        $actualHash = (Get-FileHash -LiteralPath $fullPath -Algorithm SHA256).Hash.ToLowerInvariant()
        if ($actualHash -ne $expectedHash) { throw "SHA-256 mismatch: $relativePath" }
    }
    $actualFiles = @(Get-ChildItem -LiteralPath $rootFull -File -Recurse)
    if ($actualFiles.Count -ne $seen.Count) { throw "Published file count ($($actualFiles.Count)) differs from manifest entry count ($($seen.Count))." }
}

Verify-FileManifest -Root $publishRoot -ManifestPath $publishManifest
$publishFiles = @(Get-ChildItem -LiteralPath $publishRoot -File -Recurse)
$forbiddenFiles = @($publishFiles | Where-Object {
    $_.Extension -in @('.pdb', '.cs', '.xaml', '.csproj', '.slnx', '.lock') -or
    $_.Name -like '*.Tests.dll' -or
    $_.Name -like '*.secrets.json' -or
    $_.Name -like '*.lock.json' -or
    $_.FullName -match '[\\/](\.local-tooling|user-data|browser-data|WebView2)[\\/]'
})
if ($forbiddenFiles.Count -gt 0) { throw "Development or user data found in publish output: $($forbiddenFiles.Name -join ', ')" }

$exePath = Join-Path $publishRoot 'ChatOverlay.exe'
if ((Get-PeMachine -Path $exePath) -ne 0x8664) { throw 'Published ChatOverlay.exe is not x64.' }
$exeVersion = (Get-Item -LiteralPath $exePath).VersionInfo
if ($exeVersion.ProductVersion -ne $Version) { throw "Executable product version '$($exeVersion.ProductVersion)' differs from '$Version'." }
if ($exeVersion.FileVersion -ne "$Version.0") { throw "Executable file version '$($exeVersion.FileVersion)' differs from '$Version.0'." }

$runtimeConfigPath = Join-Path $publishRoot 'ChatOverlay.runtimeconfig.json'
foreach ($runtimeFile in @('coreclr.dll', 'hostfxr.dll', 'hostpolicy.dll', 'PresentationFramework.dll', 'WindowsBase.dll')) {
    if (-not (Test-Path -LiteralPath (Join-Path $publishRoot $runtimeFile) -PathType Leaf)) { throw "Self-contained .NET/WPF runtime file is missing: $runtimeFile" }
}
$webViewLoader = Get-ChildItem -LiteralPath $publishRoot -Filter 'WebView2Loader.dll' -File -Recurse | Select-Object -First 1
if (-not $webViewLoader) { throw 'WebView2Loader.dll is missing from the published application.' }
if ((Get-PeMachine -Path $webViewLoader.FullName) -ne 0x8664) { throw 'Published WebView2Loader.dll is not x64.' }
foreach ($assembly in @('Microsoft.Web.WebView2.Core.dll', 'Microsoft.Web.WebView2.Wpf.dll')) {
    if (-not (Test-Path -LiteralPath (Join-Path $publishRoot $assembly) -PathType Leaf)) { throw "Required WebView2 assembly is missing: $assembly" }
}

$iconBytes = [IO.File]::ReadAllBytes($iconPath)
if ($iconBytes.Length -lt 6) { throw 'Application ICO is truncated.' }
$iconHeader = [BitConverter]::ToUInt16($iconBytes, 0)
$iconType = [BitConverter]::ToUInt16($iconBytes, 2)
$iconCount = [BitConverter]::ToUInt16($iconBytes, 4)
if ($iconHeader -ne 0 -or $iconType -ne 1 -or $iconCount -ne 7) { throw 'Application icon does not contain the expected seven Windows ICO sizes.' }
$expectedIconSizes = @(16, 24, 32, 48, 64, 128, 256)
for ($index = 0; $index -lt $iconCount; $index++) {
    $entryOffset = 6 + (16 * $index)
    $width = [int]$iconBytes[$entryOffset]
    $height = [int]$iconBytes[$entryOffset + 1]
    $dataLength = [BitConverter]::ToUInt32($iconBytes, $entryOffset + 8)
    $dataOffset = [BitConverter]::ToUInt32($iconBytes, $entryOffset + 12)
    if ($width -eq 0) { $width = 256 }
    if ($height -eq 0) { $height = 256 }
    if ($width -ne $expectedIconSizes[$index] -or $height -ne $expectedIconSizes[$index]) { throw 'Application ICO entries have unexpected dimensions.' }
    if ($dataOffset -lt (6 + (16 * $iconCount)) -or ($dataOffset + $dataLength) -gt $iconBytes.Length) { throw 'Application ICO contains an invalid image offset or length.' }
}

$installerHashLine = Get-Content -LiteralPath $installerManifest | Where-Object { -not [string]::IsNullOrWhiteSpace($_) }
if ($installerHashLine -notmatch '^([0-9A-Fa-f]{64}) \*(.+)$') { throw "Malformed installer checksum sidecar: $installerManifest" }
if ($Matches[2] -ne [IO.Path]::GetFileName($installerPath)) { throw 'Installer checksum names a different artifact.' }
$expectedInstallerHash = $Matches[1].ToLowerInvariant()
$actualInstallerHash = (Get-FileHash -LiteralPath $installerPath -Algorithm SHA256).Hash.ToLowerInvariant()
if ($actualInstallerHash -ne $expectedInstallerHash) { throw 'Installer SHA-256 does not match its sidecar.' }

$signature = Get-AuthenticodeSignature -LiteralPath $installerPath
if ($signature.Status -eq [System.Management.Automation.SignatureStatus]::Valid) {
    Write-Host "Installer signature: valid ($($signature.SignerCertificate.Subject))"
}
elseif ($signature.Status -eq [System.Management.Automation.SignatureStatus]::NotSigned) {
    Write-Warning 'Installer is unsigned. Windows may show publisher trust or SmartScreen warnings.'
}
else {
    Write-Warning "Installer signature status is $($signature.Status); no signature trust is claimed."
}

Write-Host "Release artifacts verified for ChatOverlay $Version (win-x64)."
Write-Host "Publish files: $($publishFiles.Count)"
Write-Host "Installer bytes: $((Get-Item -LiteralPath $installerPath).Length)"
Write-Host "Installer SHA-256: $actualInstallerHash"
