param([ValidateSet('Debug', 'Release')][string] $Configuration = 'Debug')
. (Join-Path $PSScriptRoot 'Common.ps1')
Invoke-RepositoryDotnet @('build', (Join-Path $script:RepositoryRoot 'ChatOverlay.slnx'), '--configuration', $Configuration, '--no-restore')
