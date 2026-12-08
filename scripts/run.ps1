param([ValidateSet('Debug', 'Release')][string] $Configuration = 'Debug')
. (Join-Path $PSScriptRoot 'Common.ps1')
$project = Join-Path $script:RepositoryRoot 'src\ChatOverlay\ChatOverlay.csproj'
Invoke-RepositoryDotnet @('run', '--project', $project, '--configuration', $Configuration, '--no-restore')
