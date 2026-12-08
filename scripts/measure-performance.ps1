#requires -Version 5.1
[CmdletBinding()]
param(
    [Parameter(Mandatory)][ValidateNotNullOrEmpty()][string] $Scenario,
    [ValidateRange(5, 3600)][int] $DurationSeconds = 60,
    [ValidateRange(1, 60)][int] $SampleIntervalSeconds = 1,
    [ValidateSet('Auto', 'Debug', 'Release')][string] $Configuration = 'Auto',
    [int] $ProcessId = 0,
    [string] $OutputPath
)

Set-StrictMode -Version 2.0
$ErrorActionPreference = 'Stop'
Import-Module (Join-Path $PSScriptRoot 'PerformanceMeasurement.psm1') -Force

$repositoryRoot = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$debugExecutable = Join-Path $repositoryRoot 'src\ChatOverlay\bin\Debug\net10.0-windows\ChatOverlay.exe'
$releaseExecutable = Join-Path $repositoryRoot 'src\ChatOverlay\bin\Release\net10.0-windows\ChatOverlay.exe'

try {
    $processRecords = @(Get-CimInstance -ClassName Win32_Process -Filter "Name='ChatOverlay.exe'" -Property Name, ProcessId, ParentProcessId, ExecutablePath)
} catch {
    throw "Could not enumerate ChatOverlay processes through Windows CIM/WMI: $($_.Exception.Message)"
}

$processRecordsWithPathFallback = foreach ($record in $processRecords) {
    if ($null -eq $record) { continue }
    $path = Get-OptionalProperty $record 'ExecutablePath'
    if ($null -eq $path -or ($path -is [string] -and [string]::IsNullOrWhiteSpace($path))) {
        $fallbackPath = $null
        $recordPid = Get-OptionalProperty $record 'ProcessId'
        if ($null -ne $recordPid) {
            try {
                $fallbackProcess = Get-Process -Id ([int]$recordPid) -ErrorAction Stop
                $fallbackPath = Get-OptionalProperty $fallbackProcess 'Path'
                if (-not ($fallbackPath -is [string]) -or [string]::IsNullOrWhiteSpace($fallbackPath)) {
                    try { $fallbackPath = $fallbackProcess.MainModule.FileName } catch { $fallbackPath = $null }
                }
            } catch {
                Write-Warning "Could not obtain an executable path fallback for ChatOverlay PID $recordPid; this process will not be sampled unless identity can be verified."
            }
        }
        [pscustomobject]@{
            Name = Get-OptionalProperty $record 'Name'
            ProcessId = $recordPid
            ExecutablePath = $null
            Path = $fallbackPath
        }
    } else {
        $record
    }
}

$inventory = @(Get-ChatOverlayProcessInventory -ProcessRecords $processRecordsWithPathFallback -DebugExecutablePath $debugExecutable -ReleaseExecutablePath $releaseExecutable)
if ($inventory.Count -eq 0) {
    Write-Host 'Discovered ChatOverlay processes: none.'
} else {
    Write-Host 'Discovered ChatOverlay processes:'
    foreach ($item in $inventory) {
        $identity = if ($item.IsValid) { 'verified' } else { "unverified: $($item.Reason)" }
        Write-Host ("  PID={0}; Configuration={1}; Identity={2}; PathSource={3}; ExecutablePath={4}" -f $item.ProcessId, $item.Configuration, $identity, $item.PathSource, $item.ExecutablePath)
    }
}

$applicationIdentity = Select-ChatOverlayProcess -Inventory $inventory -Configuration $Configuration -ProcessId $ProcessId
Write-Host ("Selected PID={0}; Configuration={1}; PathSource={2}; ExecutablePath={3}" -f $applicationIdentity.ProcessId, $applicationIdentity.Configuration, $applicationIdentity.PathSource, $applicationIdentity.ExecutablePath)

try {
    $applicationProcess = Get-Process -Id $applicationIdentity.ProcessId -ErrorAction Stop
    $processStartUtc = $applicationProcess.StartTime.ToUniversalTime()
} catch {
    throw "Selected ChatOverlay PID $($applicationIdentity.ProcessId) exited or its start time is unavailable before sampling: $($_.Exception.Message)"
}

function Get-CurrentProcessSnapshot {
    param([Parameter(Mandatory)][int] $SelectedProcessId, [Parameter(Mandatory)][string] $ExpectedExecutablePath)

    $records = @(Get-CimInstance -ClassName Win32_Process -Filter "Name='ChatOverlay.exe' OR Name='msedgewebview2.exe'" -Property Name, ProcessId, ParentProcessId, ExecutablePath)
    $application = @($records | Where-Object {
        $id = Get-OptionalProperty $_ 'ProcessId'
        $null -ne $id -and [int]$id -eq $SelectedProcessId -and [string](Get-OptionalProperty $_ 'Name') -ieq 'ChatOverlay.exe'
    } | Select-Object -First 1)
    if ($application.Count -eq 0) {
        return [pscustomobject]@{ Application = $null; BrowserProcesses = @(); TerminationReason = 'Selected ChatOverlay process is no longer present.' }
    }

    $path = Get-OptionalProperty $application[0] 'ExecutablePath'
    if (-not ($path -is [string]) -or [string]::IsNullOrWhiteSpace($path)) {
        try {
            $fallbackProcess = Get-Process -Id $SelectedProcessId -ErrorAction Stop
            $path = Get-OptionalProperty $fallbackProcess 'Path'
            if (-not ($path -is [string]) -or [string]::IsNullOrWhiteSpace($path)) {
                try { $path = $fallbackProcess.MainModule.FileName } catch { $path = $null }
            }
        } catch { $path = $null }
        if (-not ($path -is [string]) -or [string]::IsNullOrWhiteSpace($path)) {
            return [pscustomobject]@{ Application = $null; BrowserProcesses = @(); TerminationReason = 'ExecutablePath became unavailable in CIM and Get-Process; identity cannot be revalidated.' }
        }
    }
    try { $currentPath = [IO.Path]::GetFullPath($path) } catch {
        return [pscustomobject]@{ Application = $null; BrowserProcesses = @(); TerminationReason = 'ExecutablePath could not be normalized; identity cannot be revalidated.' }
    }
    if ($currentPath -ine $ExpectedExecutablePath) {
        return [pscustomobject]@{ Application = $null; BrowserProcesses = @(); TerminationReason = 'Selected PID no longer resolves to the initially verified executable.' }
    }

    $browserProcesses = @(Get-AssociatedWebViewProcesses -ProcessRecords $records -ApplicationProcessId $SelectedProcessId)
    return [pscustomobject]@{ Application = $application[0]; BrowserProcesses = $browserProcesses; TerminationReason = $null }
}

function Get-ProcessMetrics {
    param([AllowNull()][object[]] $Processes)

    $result = @{}
    foreach ($entry in @($Processes)) {
        if ($null -eq $entry) { continue }
        $idValue = Get-OptionalProperty $entry 'ProcessId'
        if ($null -eq $idValue) { continue }
        $id = [int]$idValue
        $metrics = [ordered]@{ CpuTotalSeconds = $null; WorkingSetBytes = $null; PrivateBytes = $null }
        try {
            $process = Get-Process -Id $id -ErrorAction Stop
            try { $metrics.CpuTotalSeconds = $process.TotalProcessorTime.TotalSeconds } catch { }
            try { $metrics.WorkingSetBytes = [long]$process.WorkingSet64 } catch { }
            try { $metrics.PrivateBytes = [long]$process.PrivateMemorySize64 } catch { }
        } catch {
            Write-Warning "Selected process PID $id exited or its performance counters are inaccessible; unavailable values will be reported as blank."
        }
        $result[[string]$id] = [pscustomobject]$metrics
    }
    return $result
}

function Write-StartupTimingMarkers {
    param([AllowNull()][string] $LocalAppData, [DateTime] $StartUtc)

    if ([string]::IsNullOrWhiteSpace($LocalAppData)) {
        Write-Host 'Startup diagnostics: unavailable because LOCALAPPDATA is not set.'
        return
    }
    $logPath = Join-Path $LocalAppData 'ChatOverlay\Logs\startup.log'
    if (-not (Test-Path -LiteralPath $logPath -PathType Leaf)) {
        Write-Host 'Startup diagnostics: file not found; no startup timing markers are available.'
        return
    }
    try { $lines = @(Get-Content -LiteralPath $logPath -ErrorAction Stop) } catch {
        Write-Host 'Startup diagnostics: file could not be read; no timing markers are available.'
        return
    }

    $report = Get-StartupTimingReport -LogLines $lines -ProcessStartUtc $StartUtc
    if ($report.Status -ne 'Available') {
        Write-Host ("Startup diagnostics: {0}; no matching timing markers are available for this process." -f $report.Status)
        return
    }
    Write-Host 'Startup timing markers (elapsed from selected process start; UTC log timestamps):'
    foreach ($marker in $report.Markers) {
        if ($null -ne $marker.ElapsedMilliseconds) {
            Write-Host ("+{0} ms {1}" -f $marker.ElapsedMilliseconds, $marker.Message)
        } else {
            Write-Host ("{0:o} {1}" -f $marker.Timestamp, $marker.Message)
        }
    }
}

$sampleRows = [Collections.Generic.List[object]]::new()
$previousCpuSeconds = @{}
$previousBrowserProcessIds = [int[]]@()
$logicalProcessorCount = [Environment]::ProcessorCount
$elapsedClock = [Diagnostics.Stopwatch]::StartNew()
$sampleClock = [Diagnostics.Stopwatch]::StartNew()
$incompleteReason = $null

Write-Host ("Scenario: {0}; requested duration: {1}s; interval: {2}s; CPU normalization processors: {3}" -f $Scenario, $DurationSeconds, $SampleIntervalSeconds, $logicalProcessorCount)
Write-StartupTimingMarkers -LocalAppData $env:LOCALAPPDATA -StartUtc $processStartUtc

while ($elapsedClock.Elapsed.TotalSeconds -lt $DurationSeconds) {
    try {
        $snapshot = Get-CurrentProcessSnapshot -SelectedProcessId $applicationIdentity.ProcessId -ExpectedExecutablePath $applicationIdentity.ExecutablePath
    } catch {
        $incompleteReason = "Process snapshot failed: $($_.Exception.Message)"
        break
    }
    if ($null -ne $snapshot.TerminationReason) {
        $incompleteReason = $snapshot.TerminationReason
        break
    }

    $processesForMetrics = @($snapshot.Application) + @($snapshot.BrowserProcesses)
    $metrics = Get-ProcessMetrics -Processes $processesForMetrics
    $elapsedSeconds = $sampleClock.Elapsed.TotalSeconds
    $sampleClock.Restart()
    $sample = New-PerformanceSample `
        -Application $snapshot.Application `
        -BrowserProcesses $snapshot.BrowserProcesses `
        -MetricsByProcessId $metrics `
        -PreviousCpuSeconds $previousCpuSeconds `
        -PreviousBrowserProcessIds $previousBrowserProcessIds `
        -ElapsedSeconds $elapsedSeconds `
        -LogicalProcessorCount $logicalProcessorCount `
        -Scenario $Scenario
    $sampleRows.Add($sample)
    if ($sample.Incomplete) {
        Write-Warning $sample.IncompleteReason
        $incompleteReason = $sample.IncompleteReason
        break
    }
    if ($sample.UnavailableMetricReason) { Write-Warning $sample.UnavailableMetricReason }
    $previousBrowserProcessIds = [int[]]@($snapshot.BrowserProcesses | ForEach-Object { [int]$_.ProcessId })

    $remaining = $DurationSeconds - $elapsedClock.Elapsed.TotalSeconds
    if ($remaining -gt 0) {
        $sleepSeconds = [math]::Min($SampleIntervalSeconds, [math]::Ceiling($remaining))
        Start-Sleep -Seconds ([int]$sleepSeconds)
    }
}

$elapsedClock.Stop()
if ($sampleRows.Count -eq 0 -and -not $incompleteReason) {
    $incompleteReason = 'No complete process samples were collected.'
}

if ($sampleRows.Count -gt 0) {
    Write-Host ("Samples collected: {0}; actual duration: {1:0.0}s" -f $sampleRows.Count, $elapsedClock.Elapsed.TotalSeconds)
    $summary = @(Get-PerformanceSummary -Samples $sampleRows.ToArray())
    $summary | Format-Table Metric, AvailableSamples, TotalSamples, Average, Minimum, Maximum -AutoSize
    if (-not [string]::IsNullOrWhiteSpace($OutputPath)) {
        $exportResult = Export-PerformanceSamples -Samples $sampleRows.ToArray() -Path $OutputPath
        Write-Host "CSV written: $($exportResult.FullPath)"
    }
} else {
    Write-Host 'No performance sample rows are available.'
}

Write-Host 'Null metric values mean unavailable, not zero. CPU is normalized across all logical processors. Working-set sums may double-count shared pages. Process-tree attribution can miss processes that appear or exit between CIM snapshots.'
if ($incompleteReason) {
    throw "Measurement incomplete: $incompleteReason"
}
