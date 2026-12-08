#requires -Version 5.1
Set-StrictMode -Version 2.0
$ErrorActionPreference = 'Stop'
Import-Module (Join-Path $PSScriptRoot 'PerformanceMeasurement.psm1') -Force

$script:Passed = 0
$script:Failed = 0

function Assert-Equal {
    param([AllowNull()][object] $Expected, [AllowNull()][object] $Actual, [Parameter(Mandatory)][string] $Message)
    if ($null -eq $Expected -and $null -eq $Actual) { return }
    if ($null -eq $Expected -or $null -eq $Actual -or $Expected -cne $Actual) {
        throw "$Message Expected '$Expected'; received '$Actual'."
    }
}

function Assert-Throws {
    param([Parameter(Mandatory)][scriptblock] $Action, [Parameter(Mandatory)][string] $ExpectedText)
    try { & $Action } catch {
        if ($_.Exception.Message.Contains($ExpectedText)) { return }
        throw "Expected an error containing '$ExpectedText'; received '$($_.Exception.Message)'."
    }
    throw "Expected an error containing '$ExpectedText', but no error was thrown."
}

function Invoke-Check {
    param([Parameter(Mandatory)][string] $Name, [Parameter(Mandatory)][scriptblock] $Action)
    try {
        & $Action
        $script:Passed++
        Write-Host "PASS $Name"
    } catch {
        $script:Failed++
        Write-Host "FAIL $Name : $($_.Exception.Message)"
    }
}

$debugPath = Join-Path $PSScriptRoot '..\src\ChatOverlay\bin\Debug\net10.0-windows\ChatOverlay.exe'
$releasePath = Join-Path $PSScriptRoot '..\src\ChatOverlay\bin\Release\net10.0-windows\ChatOverlay.exe'
$debugPath = [IO.Path]::GetFullPath($debugPath)
$releasePath = [IO.Path]::GetFullPath($releasePath)
$debugRecord = [pscustomobject]@{ Name = 'ChatOverlay.exe'; ProcessId = 101; ExecutablePath = $debugPath }
$releaseRecord = [pscustomobject]@{ Name = 'ChatOverlay.exe'; ProcessId = 202; ExecutablePath = $releasePath }
$debugInventory = @(Get-ChatOverlayProcessInventory -ProcessRecords @($debugRecord) -DebugExecutablePath $debugPath -ReleaseExecutablePath $releasePath)
$bothInventory = @(Get-ChatOverlayProcessInventory -ProcessRecords @($debugRecord, $releaseRecord) -DebugExecutablePath $debugPath -ReleaseExecutablePath $releasePath)

Invoke-Check 'No running application has an actionable error' {
    $empty = @(Get-ChatOverlayProcessInventory -ProcessRecords @() -DebugExecutablePath $debugPath -ReleaseExecutablePath $releasePath)
    Assert-Throws { Select-ChatOverlayProcess -Inventory $empty } 'No ChatOverlay.exe process is running'
}

Invoke-Check 'One valid process is selected automatically in Auto configuration' {
    $selected = Select-ChatOverlayProcess -Inventory $debugInventory
    Assert-Equal 101 $selected.ProcessId 'Selected PID differs.'
    Assert-Equal 'Debug' $selected.Configuration 'Build configuration differs.'
}

Invoke-Check 'Configuration mismatch reports the detected build and single-instance constraint' {
    Assert-Throws { Select-ChatOverlayProcess -Inventory $debugInventory -Configuration Release } 'Debug instance(s) may hold the single-instance lease'
    Assert-Throws { Select-ChatOverlayProcess -Inventory $debugInventory -Configuration Release -ProcessId 101 } 'PID 101 is a Debug build'
}

Invoke-Check 'Multiple valid processes require explicit selection' {
    Assert-Throws { Select-ChatOverlayProcess -Inventory $bothInventory } 'Multiple valid ChatOverlay processes'
}

Invoke-Check 'Explicit PID selects the matching verified process' {
    $selected = Select-ChatOverlayProcess -Inventory $bothInventory -ProcessId 202
    Assert-Equal 202 $selected.ProcessId 'Explicit PID was not selected.'
    Assert-Equal 'Release' $selected.Configuration 'Wrong build configuration selected.'
}

Invoke-Check 'Explicit configuration selects a matching single process' {
    $selected = Select-ChatOverlayProcess -Inventory $debugInventory -Configuration Debug
    Assert-Equal 101 $selected.ProcessId 'Explicit matching configuration failed.'
}

Invoke-Check 'Null executable path is unverified and rejected' {
    $record = [pscustomobject]@{ Name = 'ChatOverlay.exe'; ProcessId = 303; ExecutablePath = $null }
    $inventory = @(Get-ChatOverlayProcessInventory -ProcessRecords @($record) -DebugExecutablePath $debugPath -ReleaseExecutablePath $releasePath)
    Assert-Equal $false $inventory[0].IsValid 'Null path must not establish identity.'
    Assert-Throws { Select-ChatOverlayProcess -Inventory $inventory -ProcessId 303 } 'identity is not verified'
}

Invoke-Check 'Missing process properties are represented and never selected' {
    $record = [pscustomobject]@{ Name = 'ChatOverlay.exe' }
    $inventory = @(Get-ChatOverlayProcessInventory -ProcessRecords @($record, $null) -DebugExecutablePath $debugPath -ReleaseExecutablePath $releasePath)
    Assert-Equal 1 $inventory.Count 'Only the non-null process record should be inventoried.'
    Assert-Equal $null $inventory[0].ProcessId 'Missing PID must remain null.'
    Assert-Equal $false $inventory[0].IsValid 'A missing executable path cannot verify process identity.'
    Assert-Throws { Select-ChatOverlayProcess -Inventory $inventory } 'no executable path matches'
}

Invoke-Check 'Executable path fallback is accepted only when it matches this repository output' {
    $record = [pscustomobject]@{ Name = 'ChatOverlay.exe'; ProcessId = 404; ExecutablePath = $null; Path = $debugPath }
    $inventory = @(Get-ChatOverlayProcessInventory -ProcessRecords @($record) -DebugExecutablePath $debugPath -ReleaseExecutablePath $releasePath)
    Assert-Equal $true $inventory[0].IsValid 'Matching path fallback should validate identity.'
    Assert-Equal 'Get-Process fallback' $inventory[0].PathSource 'Fallback source should be recorded.'
    $record.Path = 'C:\Other\ChatOverlay.exe'
    $untrusted = @(Get-ChatOverlayProcessInventory -ProcessRecords @($record) -DebugExecutablePath $debugPath -ReleaseExecutablePath $releasePath)
    Assert-Equal $false $untrusted[0].IsValid 'Unrelated executable path must be rejected.'
}

Invoke-Check 'Startup diagnostics missing is reported without throwing' {
    $report = Get-StartupTimingReport -LogLines @() -ProcessStartUtc ([DateTime]::UtcNow)
    Assert-Equal 'DiagnosticsMissing' $report.Status 'Missing diagnostics status differs.'
}

Invoke-Check 'Missing startup markers are reported' {
    $report = Get-StartupTimingReport -LogLines @('2026-12-08T00:00:00.0000000+00:00 unrelated event') -ProcessStartUtc ([DateTime]::UtcNow)
    Assert-Equal 'StartupMarkerMissing' $report.Status 'Missing startup marker status differs.'
}

Invoke-Check 'Missing timing markers are reported' {
    $report = Get-StartupTimingReport -LogLines @('2026-12-08T00:00:00.0000000+00:00 Application startup entered.') -ProcessStartUtc ([DateTime]::UtcNow.AddDays(-1))
    Assert-Equal 'TimingMarkersMissing' $report.Status 'Missing timing markers status differs.'
}

Invoke-Check 'Process termination produces an incomplete row, not zero metrics' {
    $row = New-PerformanceSample -Application $null -BrowserProcesses @() -MetricsByProcessId @{} -PreviousCpuSeconds @{} -PreviousBrowserProcessIds @() -ElapsedSeconds 1 -LogicalProcessorCount 8
    Assert-Equal $true $row.Incomplete 'Terminated app must mark the row incomplete.'
    Assert-Equal $null $row.ApplicationWorkingSetMB 'Missing memory must remain null.'
}

Invoke-Check 'Missing WebView2 descendants remain unavailable instead of zero memory' {
    $children = @(Get-AssociatedWebViewProcesses -ProcessRecords @() -ApplicationProcessId 101)
    Assert-Equal 0 $children.Count 'No descendant process should be returned.'
    $metrics = @{ '101' = [pscustomobject]@{ CpuTotalSeconds = 10.0; WorkingSetBytes = 104857600; PrivateBytes = 52428800 } }
    $row = New-PerformanceSample -Application $debugRecord -BrowserProcesses $children -MetricsByProcessId $metrics -PreviousCpuSeconds @{} -PreviousBrowserProcessIds @() -ElapsedSeconds 1 -LogicalProcessorCount 8
    Assert-Equal 0 $row.BrowserProcessCount 'Known process count should be zero.'
    Assert-Equal $null $row.BrowserWorkingSetMB 'Unavailable browser memory must be null.'
    Assert-Equal 100.0 $row.ApplicationWorkingSetMB 'App working set should be reported.'
}

Invoke-Check 'Associated WebView2 descendants are selected recursively, unrelated ones excluded' {
    $processes = @(
        [pscustomobject]@{ Name = 'msedgewebview2.exe'; ProcessId = 11; ParentProcessId = 101 },
        [pscustomobject]@{ Name = 'msedgewebview2.exe'; ProcessId = 12; ParentProcessId = 11 },
        [pscustomobject]@{ Name = 'msedgewebview2.exe'; ProcessId = 90; ParentProcessId = 999 },
        [pscustomobject]@{ Name = $null; ProcessId = $null; ParentProcessId = $null }
    )
    $children = @(Get-AssociatedWebViewProcesses -ProcessRecords $processes -ApplicationProcessId 101)
    Assert-Equal 2 $children.Count 'Expected only the two associated WebView2 processes.'
}

Invoke-Check 'Appearing and disappearing WebView2 children have unavailable CPU deltas' {
    $app = $debugRecord
    $previous = @{}
    $newBrowser = [pscustomobject]@{ Name = 'msedgewebview2.exe'; ProcessId = 55; ParentProcessId = 101 }
    $metrics = @{
        '101' = [pscustomobject]@{ CpuTotalSeconds = 3.0; WorkingSetBytes = 104857600; PrivateBytes = 52428800 }
        '55' = [pscustomobject]@{ CpuTotalSeconds = 1.0; WorkingSetBytes = 52428800; PrivateBytes = 26214400 }
    }
    $appeared = New-PerformanceSample -Application $app -BrowserProcesses @($newBrowser) -MetricsByProcessId $metrics -PreviousCpuSeconds $previous -PreviousBrowserProcessIds @() -ElapsedSeconds 1 -LogicalProcessorCount 4
    Assert-Equal $null $appeared.BrowserCpuPercent 'A newly appeared child has no prior CPU baseline.'
    $nextMetrics = @{
        '101' = [pscustomobject]@{ CpuTotalSeconds = 4.0; WorkingSetBytes = 104857600; PrivateBytes = 52428800 }
    }
    $disappeared = New-PerformanceSample -Application $app -BrowserProcesses @() -MetricsByProcessId $nextMetrics -PreviousCpuSeconds $previous -PreviousBrowserProcessIds ([int[]]@(55)) -ElapsedSeconds 1 -LogicalProcessorCount 4
    Assert-Equal 0 $disappeared.BrowserProcessCount 'Process count is the current observed count.'
    Assert-Equal $null $disappeared.BrowserWorkingSetMB 'No current descendants means no browser memory value.'
    Assert-Equal $null $disappeared.BrowserCpuPercent 'A disappearing child does not report a complete CPU delta.'
}

Invoke-Check 'Successful samples preserve app/browser separation and normalized CPU deltas' {
    $browser = [pscustomobject]@{ Name = 'msedgewebview2.exe'; ProcessId = 11; ParentProcessId = 101 }
    $previous = @{}
    $firstMetrics = @{
        '101' = [pscustomobject]@{ CpuTotalSeconds = 10.0; WorkingSetBytes = 104857600; PrivateBytes = 52428800 }
        '11' = [pscustomobject]@{ CpuTotalSeconds = 5.0; WorkingSetBytes = 52428800; PrivateBytes = 26214400 }
    }
    $first = New-PerformanceSample -Application $debugRecord -BrowserProcesses @($browser) -MetricsByProcessId $firstMetrics -PreviousCpuSeconds $previous -PreviousBrowserProcessIds @() -ElapsedSeconds 1 -LogicalProcessorCount 4 -Scenario 'smoke'
    Assert-Equal $null $first.ApplicationCpuPercent 'First CPU sample should establish a baseline.'
    $secondMetrics = @{
        '101' = [pscustomobject]@{ CpuTotalSeconds = 11.0; WorkingSetBytes = 110100480; PrivateBytes = 57671680 }
        '11' = [pscustomobject]@{ CpuTotalSeconds = 5.5; WorkingSetBytes = 57671680; PrivateBytes = 31457280 }
    }
    $second = New-PerformanceSample -Application $debugRecord -BrowserProcesses @($browser) -MetricsByProcessId $secondMetrics -PreviousCpuSeconds $previous -PreviousBrowserProcessIds ([int[]]@(11)) -ElapsedSeconds 1 -LogicalProcessorCount 4 -Scenario 'smoke'
    Assert-Equal 25.0 $second.ApplicationCpuPercent 'App CPU should be normalized over four logical processors.'
    Assert-Equal 12.5 $second.BrowserCpuPercent 'Browser CPU should be normalized separately.'
    Assert-Equal 37.5 $second.CombinedCpuPercent 'Combined CPU should add both separately normalized percentages.'
    Assert-Equal 105.0 $second.ApplicationWorkingSetMB 'App memory should remain separate.'
    Assert-Equal 55.0 $second.BrowserWorkingSetMB 'Browser memory should remain separate.'
}

Invoke-Check 'Missing counters are null and summary exposes metric coverage' {
    $row = New-PerformanceSample -Application $debugRecord -BrowserProcesses @() -MetricsByProcessId @{} -PreviousCpuSeconds @{} -PreviousBrowserProcessIds @() -ElapsedSeconds 1 -LogicalProcessorCount 8
    Assert-Equal $null $row.ApplicationPrivateMB 'Unavailable private bytes must remain null.'
    $summary = @(Get-PerformanceSummary -Samples @($row))
    $metric = $summary | Where-Object Metric -eq 'ApplicationPrivateMB'
    Assert-Equal 0 $metric.AvailableSamples 'Unavailable metric must show zero available samples.'
    Assert-Equal 1 $metric.TotalSamples 'Metric coverage denominator differs.'
    Assert-Equal $null $metric.Average 'Unavailable average must remain null.'
}

Invoke-Check 'Empty measurement summary contains no fabricated values' {
    $summary = @(Get-PerformanceSummary -Samples @())
    Assert-Equal 12 $summary.Count 'Expected all metric rows even with no samples.'
    Assert-Equal $null $summary[0].Average 'Empty summary must not invent an average.'
}

Invoke-Check 'Optional CSV export, successful CSV export, and cleanup' {
    $notRequested = Export-PerformanceSamples -Samples @() -Path $null
    Assert-Equal 'NotRequested' $notRequested.Status 'Optional CSV status differs.'
    $tempRoot = [IO.Path]::GetFullPath([IO.Path]::GetTempPath()).TrimEnd([IO.Path]::DirectorySeparatorChar)
    $testDirectory = [IO.Path]::GetFullPath((Join-Path $tempRoot ("ChatOverlay-MeasurementTests-{0}" -f [guid]::NewGuid().ToString('N'))))
    [void][IO.Directory]::CreateDirectory($testDirectory)
    try {
        $csvPath = Join-Path $testDirectory 'samples.csv'
        $row = [pscustomobject]@{ Timestamp = '2026-12-08T00:00:00.0000000+00:00'; Scenario = 'csv'; ApplicationWorkingSetMB = 10.0 }
        $result = Export-PerformanceSamples -Samples @($row) -Path $csvPath
        Assert-Equal 'Written' $result.Status 'CSV export status differs.'
        Assert-Equal $true (Test-Path -LiteralPath $csvPath -PathType Leaf) 'CSV file was not created.'
        $imported = @(Import-Csv -LiteralPath $csvPath)
        Assert-Equal 1 $imported.Count 'CSV row count differs.'
        Assert-Equal 'csv' $imported[0].Scenario 'CSV content differs.'
    } finally {
        $resolvedTestDirectory = [IO.Path]::GetFullPath($testDirectory).TrimEnd([IO.Path]::DirectorySeparatorChar)
        $tempPrefix = $tempRoot + [IO.Path]::DirectorySeparatorChar
        if ($resolvedTestDirectory -ne $testDirectory.TrimEnd([IO.Path]::DirectorySeparatorChar) -or -not $resolvedTestDirectory.StartsWith($tempPrefix, [StringComparison]::OrdinalIgnoreCase)) {
            throw "Refusing to remove a test directory outside the resolved temporary root: '$resolvedTestDirectory'."
        }
        Remove-Item -LiteralPath $resolvedTestDirectory -Recurse -Force
    }
}

Write-Host ("Performance script tests: {0} passed, {1} failed." -f $script:Passed, $script:Failed)
if ($script:Failed -gt 0) { exit 1 }
