. (Join-Path $PSScriptRoot 'Common.ps1')
Invoke-RepositoryDotnet @('format', (Join-Path $script:RepositoryRoot 'ChatOverlay.slnx'), '--no-restore')
