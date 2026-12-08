param([switch] $UpdateLockFiles)
. (Join-Path $PSScriptRoot 'Common.ps1')
$arguments = @('restore', (Join-Path $script:RepositoryRoot 'ChatOverlay.slnx'), '--configfile', (Join-Path $script:RepositoryRoot 'NuGet.Config'))
if (-not $UpdateLockFiles) { $arguments += '--locked-mode' }
Invoke-RepositoryDotnet $arguments
