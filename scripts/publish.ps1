param([string] $Version = '1.0.0')

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
if ($Version -notmatch '^\d+\.\d+\.\d+$') {
    throw "Version '$Version' is invalid. Use a stable three-part version such as 1.0.0."
}

. (Join-Path $PSScriptRoot 'Common.ps1')
$project = Join-Path $script:RepositoryRoot 'src\ChatOverlay\ChatOverlay.csproj'
$nugetConfig = Join-Path $script:RepositoryRoot 'NuGet.Config'
$artifactRoot = Join-Path $script:RepositoryRoot 'artifacts'
$publishRoot = Join-Path $artifactRoot 'publish\win-x64'
$checksumRoot = Join-Path $artifactRoot 'checksums'
$checksumFile = Join-Path $checksumRoot "ChatOverlay-Publish-$Version-win-x64.sha256"
$stageRoot = Join-Path $artifactRoot ('.publish-stage-' + [guid]::NewGuid().ToString('N'))
$ownedStageRoot = [IO.Path]::GetFullPath($stageRoot)

$resolvedRepository = [IO.Path]::GetFullPath($script:RepositoryRoot).TrimEnd([IO.Path]::DirectorySeparatorChar)
foreach ($candidate in @($publishRoot, $checksumFile, $stageRoot)) {
    $resolvedCandidate = [IO.Path]::GetFullPath($candidate)
    if (-not $resolvedCandidate.StartsWith($resolvedRepository + [IO.Path]::DirectorySeparatorChar, [StringComparison]::OrdinalIgnoreCase)) {
        throw "Refusing to use a release path outside the repository: $resolvedCandidate"
    }
}
if (Test-Path -LiteralPath $publishRoot) {
    throw "Publish output already exists: $publishRoot. Move or remove only this generated release output before publishing again."
}
if (Test-Path -LiteralPath $checksumFile) {
    throw "Checksum manifest already exists: $checksumFile. Move or remove this generated manifest before publishing again."
}

New-Item -ItemType Directory -Path $artifactRoot -Force | Out-Null
New-Item -ItemType Directory -Path $stageRoot | Out-Null
try {
    Invoke-RepositoryDotnet @(
        'restore', $project, '--runtime', 'win-x64', '--locked-mode',
        '--configfile', $nugetConfig,
        '-p:SelfContained=true')

    Invoke-RepositoryDotnet @(
        'publish', $project,
        '--configuration', 'Release',
        '--runtime', 'win-x64',
        '--self-contained', 'true',
        '--no-restore',
        '--output', $stageRoot,
        '-p:PlatformTarget=x64',
        '-p:UseAppHost=true',
        '-p:PublishSingleFile=false',
        '-p:PublishTrimmed=false',
        '-p:PublishAot=false',
        '-p:DebugSymbols=false',
        '-p:DebugType=None',
        "-p:Version=$Version",
        "-p:AssemblyVersion=$Version.0",
        "-p:FileVersion=$Version.0",
        "-p:InformationalVersion=$Version")

    $requiredFiles = @(
        'ChatOverlay.exe',
        'ChatOverlay.dll',
        'ChatOverlay.deps.json',
        'ChatOverlay.runtimeconfig.json',
        'coreclr.dll',
        'hostfxr.dll',
        'hostpolicy.dll',
        'PresentationFramework.dll',
        'WindowsBase.dll',
        'Microsoft.Web.WebView2.Core.dll',
        'Microsoft.Web.WebView2.Wpf.dll')
    foreach ($file in $requiredFiles) {
        if (-not (Test-Path -LiteralPath (Join-Path $stageRoot $file) -PathType Leaf)) {
            throw "Publish output is incomplete: required file '$file' was not generated."
        }
    }
    if (-not (Get-ChildItem -LiteralPath $stageRoot -Filter 'WebView2Loader.dll' -File -Recurse)) {
        throw 'Publish output is incomplete: the WebView2 native loader for win-x64 was not generated.'
    }

    $exeVersion = (Get-Item -LiteralPath (Join-Path $stageRoot 'ChatOverlay.exe')).VersionInfo.ProductVersion
    if ($exeVersion -ne $Version) {
        throw "Published executable product version '$exeVersion' does not match requested version '$Version'."
    }

    $forbiddenFiles = @(Get-ChildItem -LiteralPath $stageRoot -File -Recurse | Where-Object {
        $_.Extension -in @('.pdb', '.cs', '.xaml', '.csproj', '.slnx', '.lock') -or
        $_.Name -like '*.Tests.dll' -or
        $_.Name -like '*.lock.json' -or
        $_.Name -like '*.secrets.json' -or
        $_.FullName -match '[\\/](\.local-tooling|user-data|browser-data|WebView2)[\\/]'
    })
    if ($forbiddenFiles.Count -gt 0) {
        throw "Publish output contains development or user-data files: $($forbiddenFiles.Name -join ', ')"
    }

    New-Item -ItemType Directory -Path (Split-Path -Parent $publishRoot) -Force | Out-Null
    [IO.Directory]::Move($stageRoot, $publishRoot)
    New-Item -ItemType Directory -Path $checksumRoot -Force | Out-Null
    $manifestLines = @(
        Get-ChildItem -LiteralPath $publishRoot -File -Recurse |
            Sort-Object FullName |
            ForEach-Object {
                $relativePath = $_.FullName.Substring($publishRoot.Length).TrimStart([IO.Path]::DirectorySeparatorChar)
                $hash = (Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash.ToLowerInvariant()
                "$hash *$relativePath"
            })
    if ($manifestLines.Count -eq 0) { throw 'No files were published; checksum manifest was not created.' }
    [IO.File]::WriteAllLines($checksumFile, $manifestLines, [Text.UTF8Encoding]::new($false))
    Write-Host "Published ChatOverlay $Version for win-x64: $publishRoot"
    Write-Host "SHA-256 manifest: $checksumFile"
}
finally {
    if (Test-Path -LiteralPath $stageRoot) {
        $resolvedStage = [IO.Path]::GetFullPath($stageRoot)
        if ($resolvedStage -eq $ownedStageRoot -and $resolvedStage.StartsWith($resolvedRepository + [IO.Path]::DirectorySeparatorChar, [StringComparison]::OrdinalIgnoreCase)) {
            Remove-Item -LiteralPath $resolvedStage -Recurse -Force
        }
    }
}
