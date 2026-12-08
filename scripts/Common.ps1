Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$script:RepositoryRoot = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$script:Dotnet = (Get-Command dotnet -ErrorAction SilentlyContinue).Source
if (-not $script:Dotnet -and (Test-Path 'C:\Program Files\dotnet\dotnet.exe')) {
    $script:Dotnet = 'C:\Program Files\dotnet\dotnet.exe'
}
if (-not $script:Dotnet) {
    throw 'The .NET CLI was not found. Install .NET SDK 10.0.404 or later in the 10.0 feature band.'
}

function Invoke-RepositoryDotnet {
    param([Parameter(Mandatory)][string[]] $Arguments)

    $previous = @{
        DOTNET_CLI_HOME = $env:DOTNET_CLI_HOME
        NUGET_PACKAGES = $env:NUGET_PACKAGES
        DOTNET_CLI_TELEMETRY_OPTOUT = $env:DOTNET_CLI_TELEMETRY_OPTOUT
        DOTNET_NOLOGO = $env:DOTNET_NOLOGO
    }
    Push-Location $script:RepositoryRoot
    try {
        $env:DOTNET_CLI_HOME = Join-Path $script:RepositoryRoot '.local-tooling\dotnet'
        $env:NUGET_PACKAGES = Join-Path $script:RepositoryRoot '.local-tooling\nuget'
        $env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
        $env:DOTNET_NOLOGO = '1'

        $sdkVersion = (& $script:Dotnet --version | Out-String).Trim()
        if ($LASTEXITCODE -ne 0) { throw "The .NET SDK could not be selected from global.json (exit code $LASTEXITCODE)." }
        $sdkConfiguration = Get-Content (Join-Path $script:RepositoryRoot 'global.json') -Raw | ConvertFrom-Json
        $expectedVersion = [version]$sdkConfiguration.sdk.version
        $selectedVersion = [version]$sdkVersion
        if ($selectedVersion.Major -ne $expectedVersion.Major -or $selectedVersion.Minor -ne $expectedVersion.Minor -or [math]::Floor($selectedVersion.Build / 100) -ne [math]::Floor($expectedVersion.Build / 100)) {
            throw "global.json requires SDK $($sdkConfiguration.sdk.version) in its configured feature band; dotnet selected $sdkVersion."
        }

        & $script:Dotnet @Arguments
        if ($LASTEXITCODE -ne 0) {
            throw "dotnet $($Arguments -join ' ') failed with exit code $LASTEXITCODE."
        }
    }
    finally {
        try {
            Pop-Location
        }
        finally {
            foreach ($name in $previous.Keys) {
                [Environment]::SetEnvironmentVariable($name, $previous[$name], 'Process')
            }
        }
    }
}
