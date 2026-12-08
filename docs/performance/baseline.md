# ChatOverlay performance baseline

## User-reported performance reference

For OVERLAY-006 acceptance, the user supplied the following recorded values. They have not been independently reproduced in this workspace. Treat them as a reported reference snapshot, not a before/after comparison or evidence of an optimization. Attribution for the private-memory values (native app versus app plus WebView2) and the precise sampling conditions were not specified.

| Metric | User-reported result | Attribution/limit |
|---|---:|---|
| Startup to browser reveal | 2.18 s | Reported; measurement conditions not independently checked. |
| Expanded idle CPU | 0.27% | Reported; sampler configuration/period not independently checked. |
| Collapsed idle CPU | 0.01% | Reported; sampler configuration/period not independently checked. |
| Hide Conversation idle CPU | 0.30% | Reported; sampler configuration/period not independently checked. |
| Expanded private memory | 543.12 MB | Reported; process attribution not specified. |
| Collapsed private memory | 499.64 MB | Reported; process attribution not specified. |
| Hide Conversation private memory | 518.61 MB | Reported; process attribution not specified. |

These values are not comparative improvements and do not establish extended stability. The repeatable sampler procedure below remains the way to collect new, explicitly attributed samples. Do not treat source-level expectations as measured improvements.

The script reads the bounded `%LOCALAPPDATA%\ChatOverlay\Logs\startup.log` and prints only recognized startup timing milestone lines from the latest `Application startup entered` segment. It calculates elapsed times from the selected ChatOverlay process's observed OS start time to the UTC timestamps on these milestone lines. The markers distinguish settings loading, first WPF content render, first WebView2 environment creation, controller initialization, initial navigation completion, and the host's browser-content reveal. A successful navigation/reveal does not mean all website-controlled asynchronous rendering has completed.

## Repeatable collection

The inspected executable paths are `src\ChatOverlay\bin\Debug\net10.0-windows\ChatOverlay.exe` and `src\ChatOverlay\bin\Release\net10.0-windows\ChatOverlay.exe`. `scripts/run.ps1` invokes `dotnet run` with its `-Configuration` value, which defaults to Debug. ChatOverlay is single-instance; a different-configuration launch can activate the existing process instead of starting the requested GUI. The sampler therefore defaults to `-Configuration Auto`, discovers the actual executable, and reports PID, path and configuration. Do not assume a Release `dotnet run` started a Release GUI when an existing Debug instance holds the single-instance lease.

Run from the repository root after restore and build. Launch ChatOverlay normally and manually set up each scenario before starting its sample. Use the same machine, display scale, network state, configuration, idle duration, and ChatGPT page when comparing runs. Collect three 60-second samples per scenario and preserve the CSV outside source control if you want a comparison history.

```powershell
.\scripts\restore.ps1
.\scripts\build.ps1 -Configuration Debug
.\scripts\run.ps1 -Configuration Debug
.\scripts\measure-performance.ps1 -Scenario 'Expanded idle' -Configuration Auto -DurationSeconds 60 -OutputPath "$env:TEMP\chat-overlay-expanded-1.csv"
```

`run.ps1` opens the app and returns when the GUI process exits; start the measurement command in another PowerShell window while the app remains open. The sampler prints discovered PIDs, executable paths, path source and determinable build configurations. It selects one valid process automatically or requires `-ProcessId` when multiple qualify. `-Configuration Debug` or `Release` filters the detected process and reports mismatches without launching, closing or restarting anything. If CIM omits a path, the sampler attempts `Get-Process.Path` and then `MainModule.FileName`; it still refuses to sample unless the resolved path matches this repository's Debug or Release ChatOverlay executable. Only descendant WebView2 processes are included; unrelated Edge and other applications are excluded.

To verify the mocked, deterministic script logic without launching ChatOverlay, run `.\scripts\test-measure-performance.ps1`. The script is dependency-free and declares Windows PowerShell 5.1 as its minimum PowerShell version.

Repeat, changing only scenario setup and output filename:

| Scenario | Setup before sample |
|---|---|
| Cold startup | Close ChatOverlay normally and wait until its process exits. Relaunch after a reboot or after the machine's caches have cooled; start the sampler once the window is open. Record the latest startup markers. Do not clear the WebView2 profile. |
| Warm startup | Close normally, relaunch without rebooting, then sample and record the latest startup markers. Existing OS/WebView2 caches are retained. |
| Expanded idle | Leave the main window expanded on the same stable page without typing for 60 seconds. |
| Collapsed idle | Collapse to the launcher, wait for animations/transitions to settle, then sample 60 seconds. |
| Hide Conversation idle | Expand the main window, turn on Hide Conversation, wait for the neutral surface, then sample 60 seconds. |
| Active response | Start an ordinary user-requested response; begin sampling after streaming starts. Do not use a special test prompt containing sensitive data. |
| Repeated collapse/restore | Perform 10 collapse/restore cycles before a 60-second expanded-idle sample; compare to the baseline and inspect process counts. |
| Popup lifecycle | Open and close a supported user-initiated browser popup 10 times, then sample; do not capture authentication URLs. |
| Shutdown | Close through the normal app UI while watching the process in Task Manager; optionally time from the close action until the ChatOverlay and descendant WebView2 processes exit. Do not use force termination. |

To derive a repeatable application cleanup duration from the lifecycle log after a normal close, run this in PowerShell. It compares the latest `Shutdown requested` event to the latest `Single-instance lease released` event; it requires no process termination:

```powershell
$log = Join-Path $env:LOCALAPPDATA 'ChatOverlay\Logs\startup.log'
$lines = Get-Content -LiteralPath $log
$shutdown = $lines | Where-Object { $_ -match 'Shutdown requested; presentation callbacks disabled\.' } | Select-Object -Last 1
$released = $lines | Where-Object { $_ -match 'Single-instance lease released\.' } | Select-Object -Last 1
$start = [DateTimeOffset]::Parse(($shutdown -split ' ', 2)[0])
$end = [DateTimeOffset]::Parse(($released -split ' ', 2)[0])
$end - $start
```

This measures the app's logged cleanup path, not the delay between clicking Close and WPF dispatching the shutdown callback. Repeat three times and report median/range. If either marker is absent, report the attempt as incomplete rather than inventing a duration.

For each scenario, run three times and retain median and range of sample averages/peaks. The app's startup log may be opened by the measurement script, but it prints only a whitelist of startup event lines and does not print navigation URLs, exception text or conversation content.

## Metrics and limits

`measure-performance.ps1` reports app and associated-browser CPU percentages, working set, private bytes, WebView2 process count, total selected process count, sample count, and elapsed duration. CPU is normalized over all logical processors (100% means all logical processors fully busy). The first sample establishes the CPU baseline and can understate the average slightly. Working-set sums can double-count shared pages. Parent-child attribution can miss short-lived processes, intermediate non-WebView processes, or processes that exit between samples. Sampling is approximate and may itself add small overhead. Process access errors are surfaced as warnings rather than silently represented as zero. No administrator rights or extra packages are required.

The script does not inspect browser profiles, cookies, authentication state, URLs, web page content or unrelated applications. Memory during an active response is site/runtime-dependent; report the scenario and range rather than treating one value as a universal target.
