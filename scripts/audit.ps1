Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'Common.ps1')
Invoke-RepositoryDotnet @(
    'package', 'list',
    '--project', (Join-Path $script:RepositoryRoot 'ChatOverlay.slnx'),
    '--vulnerable', '--include-transitive', '--no-restore')
