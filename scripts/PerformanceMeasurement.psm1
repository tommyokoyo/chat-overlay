#requires -Version 5.1
Set-StrictMode -Version 2.0

function Get-ChatOverlayProcessInventory {
    param(
        [AllowNull()][object[]] $ProcessRecords,
        [Parameter(Mandatory)][string] $DebugExecutablePath,
        [Parameter(Mandatory)][string] $ReleaseExecutablePath
    )

    $records = @($ProcessRecords)
    $inventory = foreach ($record in $records) {
        if ($null -eq $record) { continue }
        $name = Get-OptionalProperty $record 'Name'
        if ($name -and [string]$name -ine 'ChatOverlay.exe') { continue }

        $processIdValue = Get-OptionalProperty $record 'ProcessId'
        $processId = $null
        if ($null -ne $processIdValue) {
            try { $processId = [int]$processIdValue } catch { $processId = $null }
        }

        $pathValue = Get-OptionalProperty $record 'ExecutablePath'
        $pathSource = 'CIM'
        if ($null -eq $pathValue -or ($pathValue -is [string] -and [string]::IsNullOrWhiteSpace($pathValue))) {
            $pathValue = Get-OptionalProperty $record 'Path'
            if ($null -ne $pathValue) { $pathSource = 'Get-Process fallback' }
        }
        $executablePath = $null
        if ($pathValue -is [string] -and -not [string]::IsNullOrWhiteSpace($pathValue)) {
            try { $executablePath = [IO.Path]::GetFullPath($pathValue) } catch { $executablePath = $null }
        }

        $configuration = 'Unknown'
        $isValid = $false
        $reason = 'Executable path is unavailable or does not match this repository build output.'
        if ($executablePath -and $executablePath -ieq [IO.Path]::GetFullPath($DebugExecutablePath)) {
            $configuration = 'Debug'
            $isValid = $true
            $reason = $null
        } elseif ($executablePath -and $executablePath -ieq [IO.Path]::GetFullPath($ReleaseExecutablePath)) {
            $configuration = 'Release'
            $isValid = $true
            $reason = $null
        }

        [pscustomobject]@{
            Name = if ($name) { [string]$name } else { 'ChatOverlay.exe' }
            ProcessId = $processId
            ExecutablePath = $executablePath
            PathSource = if ($executablePath) { $pathSource } else { 'Unavailable' }
            Configuration = $configuration
            IsValid = $isValid
            Reason = $reason
        }
    }

    return @($inventory)
}

function Select-ChatOverlayProcess {
    param(
        [AllowNull()][object[]] $Inventory,
        [ValidateSet('Auto', 'Debug', 'Release')][string] $Configuration = 'Auto',
        [int] $ProcessId = 0
    )

    $all = @($Inventory)
    if ($all.Count -eq 0) {
        throw 'No ChatOverlay.exe process is running. Launch ChatOverlay from this repository with scripts/run.ps1, then retry.'
    }

    $valid = @($all | Where-Object { $_.IsValid -and $null -ne $_.ProcessId })
    if ($ProcessId -gt 0) {
        $pidMatches = @($all | Where-Object { $null -ne $_.ProcessId -and $_.ProcessId -eq $ProcessId })
        if ($pidMatches.Count -ne 1) {
            throw "ProcessId $ProcessId was not found among the discovered ChatOverlay.exe processes. See the discovery list above and choose a listed PID."
        }
        $selected = $pidMatches[0]
        if (-not $selected.IsValid) {
            throw "PID $ProcessId cannot be sampled because its executable identity is not verified: $($selected.Reason) Path: '$($selected.ExecutablePath)'."
        }
        if ($Configuration -ne 'Auto' -and $selected.Configuration -ne $Configuration) {
            throw "PID $ProcessId is a $($selected.Configuration) build, but -Configuration $Configuration was requested. Select -Configuration Auto or the discovered configuration. A running Debug instance may hold the single-instance lease, so do not launch another build to work around this mismatch."
        }
        return $selected
    }

    if ($Configuration -ne 'Auto') {
        $valid = @($valid | Where-Object { $_.Configuration -eq $Configuration })
        if ($valid.Count -eq 0) {
            $available = @($all | Where-Object IsValid | ForEach-Object { "PID $($_.ProcessId): $($_.Configuration) at '$($_.ExecutablePath)'" })
            if ($available.Count -eq 0) { $available = @($all | ForEach-Object { "PID $($_.ProcessId): identity unavailable ('$($_.ExecutablePath)')" }) }
            $foundConfigurations = @($all | Where-Object IsValid | ForEach-Object Configuration | Select-Object -Unique)
            $blockingInstances = if ($foundConfigurations.Count -gt 0) { "$($foundConfigurations -join ', ') instance(s) may hold the single-instance lease." } else { 'A process with an unverified path may be unrelated; do not terminate it automatically.' }
            throw "No running $Configuration ChatOverlay process matches this repository. Discovered: $($available -join '; '). $blockingInstances Use -Configuration Auto or close the intended ChatOverlay instance normally before launching the requested configuration."
        }
    }

    if ($valid.Count -eq 1) { return $valid[0] }
    if ($valid.Count -gt 1) {
        throw "Multiple valid ChatOverlay processes were discovered. Select one explicitly with -ProcessId."
    }

    throw "ChatOverlay.exe is running, but no executable path matches this repository's Debug or Release output. Do not sample an unverified process. Check the discovery list and launch the intended build with scripts/run.ps1."
}

function Get-AssociatedWebViewProcesses {
    param(
        [AllowNull()][object[]] $ProcessRecords,
        [Parameter(Mandatory)][int] $ApplicationProcessId
    )

    $records = @($ProcessRecords)
    $selected = [Collections.Generic.List[object]]::new()
    $parentIds = [Collections.Generic.HashSet[int]]::new()
    [void]$parentIds.Add($ApplicationProcessId)
    do {
        $foundChild = $false
        foreach ($record in $records) {
            if ($null -eq $record) { continue }
            $name = Get-OptionalProperty $record 'Name'
            if (-not $name -or [string]$name -ine 'msedgewebview2.exe') { continue }
            $idValue = Get-OptionalProperty $record 'ProcessId'
            $parentValue = Get-OptionalProperty $record 'ParentProcessId'
            if ($null -eq $idValue -or $null -eq $parentValue) { continue }
            try {
                $id = [int]$idValue
                $parentId = [int]$parentValue
            } catch { continue }
            $alreadySelected = @($selected | Where-Object { $_.ProcessId -eq $id }).Count -gt 0
            if ($parentIds.Contains($parentId) -and -not $alreadySelected) {
                $selected.Add([pscustomobject]@{ Name = [string]$name; ProcessId = $id; ParentProcessId = $parentId })
                [void]$parentIds.Add($id)
                $foundChild = $true
            }
        }
    } while ($foundChild)

    return $selected.ToArray()
}

function New-PerformanceSample {
    param(
        [AllowNull()][object] $Application,
        [AllowNull()][object[]] $BrowserProcesses,
        [AllowNull()][hashtable] $MetricsByProcessId,
        [AllowNull()][hashtable] $PreviousCpuSeconds,
        [AllowNull()][int[]] $PreviousBrowserProcessIds,
        [double] $ElapsedSeconds,
        [ValidateRange(1, 1024)][int] $LogicalProcessorCount,
        [string] $Scenario = ''
    )

    $browser = @($BrowserProcesses)
    $metrics = if ($null -ne $MetricsByProcessId) { $MetricsByProcessId } else { @{} }
    $previousCpu = if ($null -ne $PreviousCpuSeconds) { $PreviousCpuSeconds } else { @{} }
    $previousBrowserIds = if ($null -ne $PreviousBrowserProcessIds) { @($PreviousBrowserProcessIds) } else { @() }
    $row = [ordered]@{
        Timestamp = [DateTimeOffset]::Now.ToString('o')
        Scenario = $Scenario
        ApplicationPid = $null
        ApplicationProcessCount = 0
        ApplicationCpuPercent = $null
        CombinedCpuPercent = $null
        ApplicationWorkingSetMB = $null
        ApplicationPrivateMB = $null
        BrowserProcessCount = $browser.Count
        BrowserCpuPercent = $null
        BrowserWorkingSetMB = $null
        BrowserPrivateMB = $null
        TotalProcessCount = $browser.Count
        TotalWorkingSetMB = $null
        TotalPrivateMB = $null
        SampleSeconds = if ($ElapsedSeconds -gt 0) { [math]::Round($ElapsedSeconds, 2) } else { $null }
        Incomplete = $false
        IncompleteReason = $null
        UnavailableMetricReason = $null
    }

    if ($null -eq $Application) {
        $row.Incomplete = $true
        $row.IncompleteReason = 'ChatOverlay process disappeared before this sample.'
        return [pscustomobject]$row
    }

    $appIdValue = Get-OptionalProperty $Application 'ProcessId'
    if ($null -eq $appIdValue) {
        $row.Incomplete = $true
        $row.IncompleteReason = 'ChatOverlay process identity is missing during sampling.'
        return [pscustomobject]$row
    }
    $appId = [int]$appIdValue
    $row.ApplicationPid = $appId
    $row.ApplicationProcessCount = 1
    $row.TotalProcessCount = 1 + $browser.Count

    $appMetrics = Get-MetricRecord $metrics $appId
    $appWorkingSet = Get-OptionalNumber $appMetrics 'WorkingSetBytes'
    $appPrivate = Get-OptionalNumber $appMetrics 'PrivateBytes'
    $appCpu = Get-OptionalNumber $appMetrics 'CpuTotalSeconds'
    if ($null -ne $appWorkingSet) { $row.ApplicationWorkingSetMB = [math]::Round($appWorkingSet / 1MB, 1) }
    if ($null -ne $appPrivate) { $row.ApplicationPrivateMB = [math]::Round($appPrivate / 1MB, 1) }
    if ($null -eq $appWorkingSet -or $null -eq $appPrivate -or $null -eq $appCpu) {
        $row.Incomplete = $true
        $row.IncompleteReason = 'One or more ChatOverlay performance counters were unavailable.'
    }

    $appCpuKey = [string]$appId
    if ($null -ne $appCpu -and $previousCpu.ContainsKey($appCpuKey) -and $ElapsedSeconds -gt 0 -and $appCpu -ge $previousCpu[$appCpuKey]) {
        $row.ApplicationCpuPercent = [math]::Round(100 * ($appCpu - $previousCpu[$appCpuKey]) / ($ElapsedSeconds * $LogicalProcessorCount), 2)
    }
    if ($null -ne $appCpu) { $previousCpu[$appCpuKey] = $appCpu }

    if ($browser.Count -gt 0) {
        $browserWorkingSet = [double]0
        $browserPrivate = [double]0
        $browserCpuDelta = [double]0
        $browserMemoryAvailable = $true
        $browserCpuAvailable = $ElapsedSeconds -gt 0
        $currentBrowserIds = [Collections.Generic.List[int]]::new()
        foreach ($browserProcess in $browser) {
            if ($null -eq $browserProcess) { $browserMemoryAvailable = $false; $browserCpuAvailable = $false; continue }
            $browserIdValue = Get-OptionalProperty $browserProcess 'ProcessId'
            if ($null -eq $browserIdValue) { $browserMemoryAvailable = $false; $browserCpuAvailable = $false; continue }
            $browserId = [int]$browserIdValue
            $currentBrowserIds.Add($browserId)
            $browserMetric = Get-MetricRecord $metrics $browserId
            $ws = Get-OptionalNumber $browserMetric 'WorkingSetBytes'
            $priv = Get-OptionalNumber $browserMetric 'PrivateBytes'
            $cpu = Get-OptionalNumber $browserMetric 'CpuTotalSeconds'
            if ($null -eq $ws -or $null -eq $priv) {
                $browserMemoryAvailable = $false
            } else {
                $browserWorkingSet += $ws
                $browserPrivate += $priv
            }
            $key = [string]$browserId
            if ($null -eq $cpu -or -not $previousCpu.ContainsKey($key) -or $cpu -lt $previousCpu[$key]) {
                $browserCpuAvailable = $false
            } else {
                $browserCpuDelta += $cpu - $previousCpu[$key]
            }
            if ($null -ne $cpu) { $previousCpu[$key] = $cpu }
        }
        $exitedBrowserIds = @($previousBrowserIds | Where-Object { $currentBrowserIds -notcontains $_ })
        if ($exitedBrowserIds.Count -gt 0) { $browserCpuAvailable = $false }
        if ($browserMemoryAvailable) {
            $row.BrowserWorkingSetMB = [math]::Round($browserWorkingSet / 1MB, 1)
            $row.BrowserPrivateMB = [math]::Round($browserPrivate / 1MB, 1)
        }
        if ($browserCpuAvailable) {
            $row.BrowserCpuPercent = [math]::Round(100 * $browserCpuDelta / ($ElapsedSeconds * $LogicalProcessorCount), 2)
        }
        if (-not $browserMemoryAvailable -or -not $browserCpuAvailable) {
            $row.UnavailableMetricReason = 'One or more associated WebView2 process counters or CPU deltas were unavailable for this sample.'
        }
    }

    if ($null -ne $row.ApplicationCpuPercent -and $null -ne $row.BrowserCpuPercent) {
        $row.CombinedCpuPercent = [math]::Round($row.ApplicationCpuPercent + $row.BrowserCpuPercent, 2)
    }

    if ($null -ne $row.ApplicationWorkingSetMB -and $null -ne $row.BrowserWorkingSetMB) {
        $row.TotalWorkingSetMB = [math]::Round($row.ApplicationWorkingSetMB + $row.BrowserWorkingSetMB, 1)
    }
    if ($null -ne $row.ApplicationPrivateMB -and $null -ne $row.BrowserPrivateMB) {
        $row.TotalPrivateMB = [math]::Round($row.ApplicationPrivateMB + $row.BrowserPrivateMB, 1)
    }

    return [pscustomobject]$row
}

function Get-PerformanceSummary {
    param([AllowNull()][object[]] $Samples)

    $rows = @($Samples)
    $names = @(
        'ApplicationCpuPercent', 'BrowserCpuPercent', 'CombinedCpuPercent', 'ApplicationWorkingSetMB', 'ApplicationPrivateMB',
        'BrowserWorkingSetMB', 'BrowserPrivateMB', 'TotalWorkingSetMB', 'TotalPrivateMB',
        'ApplicationProcessCount', 'BrowserProcessCount', 'TotalProcessCount'
    )
    foreach ($name in $names) {
        $values = @($rows | ForEach-Object {
            $value = Get-OptionalProperty $_ $name
            if ($null -ne $value -and $value -is [ValueType]) { [double]$value }
        })
        $average = $null
        $minimum = $null
        $maximum = $null
        if ($values.Count -gt 0) {
            $stats = $values | Measure-Object -Average -Minimum -Maximum
            $average = [math]::Round([double]$stats.Average, 2)
            $minimum = [math]::Round([double]$stats.Minimum, 2)
            $maximum = [math]::Round([double]$stats.Maximum, 2)
        }
        [pscustomobject]@{ Metric = $name; AvailableSamples = $values.Count; TotalSamples = $rows.Count; Average = $average; Minimum = $minimum; Maximum = $maximum }
    }
}

function Get-StartupTimingReport {
    param(
        [AllowNull()][string[]] $LogLines,
        [AllowNull()][DateTime] $ProcessStartUtc
    )

    $lines = @($LogLines)
    if ($lines.Count -eq 0) { return [pscustomobject]@{ Status = 'DiagnosticsMissing'; Markers = @() } }
    $startIndexes = @()
    for ($index = 0; $index -lt $lines.Count; $index++) {
        if ([string]$lines[$index] -match 'Application startup entered\.') { $startIndexes += $index }
    }
    if ($startIndexes.Count -eq 0) { return [pscustomobject]@{ Status = 'StartupMarkerMissing'; Markers = @() } }

    $segmentStart = $startIndexes[-1]
    $markers = [Collections.Generic.List[object]]::new()
    $allowed = 'Presentation settings loaded in|Main window first content rendered at|WebView2 environment initialization completed in|WebView2 controller initialization completed in|Application-initiated initial navigation requested at|Browser navigation completed at|Browser content revealed after successful top-level navigation'
    for ($index = $segmentStart; $index -lt $lines.Count; $index++) {
        $line = [string]$lines[$index]
        if ($line -notmatch $allowed) { continue }
        $match = [regex]::Match($line, '^(?<timestamp>\S+) (?<message>.*)$')
        if (-not $match.Success) { continue }
        $eventTime = [DateTimeOffset]::MinValue
        if (-not [DateTimeOffset]::TryParse($match.Groups['timestamp'].Value, [Globalization.CultureInfo]::InvariantCulture, [Globalization.DateTimeStyles]::RoundtripKind, [ref]$eventTime)) { continue }
        if ($null -ne $ProcessStartUtc -and $eventTime.UtcDateTime -lt $ProcessStartUtc) { continue }
        $elapsedMs = $null
        if ($null -ne $ProcessStartUtc) { $elapsedMs = [math]::Round(($eventTime.UtcDateTime - $ProcessStartUtc).TotalMilliseconds, 0) }
        $markers.Add([pscustomobject]@{ Timestamp = $eventTime; ElapsedMilliseconds = $elapsedMs; Message = $match.Groups['message'].Value })
    }
    if ($markers.Count -eq 0) { return [pscustomobject]@{ Status = 'TimingMarkersMissing'; Markers = @() } }
    return [pscustomobject]@{ Status = 'Available'; Markers = $markers.ToArray() }
}

function Export-PerformanceSamples {
    param([AllowNull()][object[]] $Samples, [AllowNull()][string] $Path)

    if ([string]::IsNullOrWhiteSpace($Path)) { return [pscustomobject]@{ Status = 'NotRequested'; FullPath = $null } }
    $rows = @($Samples)
    if ($rows.Count -eq 0) { throw 'Cannot export a CSV because there are no sample rows.' }
    $fullPath = [IO.Path]::GetFullPath($Path)
    try {
        $rows | Export-Csv -LiteralPath $fullPath -NoTypeInformation -Encoding utf8 -ErrorAction Stop
    } catch {
        throw "Could not export performance samples to '$fullPath': $($_.Exception.Message)"
    }
    return [pscustomobject]@{ Status = 'Written'; FullPath = $fullPath }
}

function Get-OptionalProperty {
    param([AllowNull()][object] $InputObject, [Parameter(Mandatory)][string] $Name)
    if ($null -eq $InputObject) { return $null }
    $property = $InputObject.PSObject.Properties[$Name]
    if ($null -eq $property) { return $null }
    return $property.Value
}

function Get-OptionalNumber {
    param([AllowNull()][object] $InputObject, [Parameter(Mandatory)][string] $Name)
    $value = Get-OptionalProperty $InputObject $Name
    if ($null -eq $value) { return $null }
    try { return [double]$value } catch { return $null }
}

function Get-MetricRecord {
    param([hashtable] $Metrics, [int] $ProcessId)
    $key = [string]$ProcessId
    if ($null -eq $Metrics -or -not $Metrics.ContainsKey($key)) { return $null }
    return $Metrics[$key]
}

Export-ModuleMember -Function Get-ChatOverlayProcessInventory, Select-ChatOverlayProcess, Get-AssociatedWebViewProcesses, New-PerformanceSample, Get-PerformanceSummary, Get-StartupTimingReport, Get-OptionalProperty, Export-PerformanceSamples
