param(
    [string]$Executable = (Join-Path $PSScriptRoot 'dist\StillNotch.exe'),
    [ValidateRange(10, 120)]
    [int]$Seconds = 15
)

$ErrorActionPreference = 'Stop'
$binary = (Resolve-Path -LiteralPath $Executable).Path
$app = Start-Process -FilePath $binary -ArgumentList '--performance-check' -WindowStyle Hidden -PassThru
try {
    Start-Sleep -Seconds 3
    $app.Refresh()
    if ($app.HasExited) { throw "StillNotch exited during startup ($($app.ExitCode))." }
    $cpuStart = $app.TotalProcessorTime.TotalMilliseconds
    $clock = [Diagnostics.Stopwatch]::StartNew()
    $peakWorkingSet = [long]0
    $peakPrivate = [long]0

    for ($sample = 0; $sample -lt $Seconds; $sample++) {
        Start-Sleep -Seconds 1
        $app.Refresh()
        if ($app.HasExited) { throw "StillNotch exited during measurement ($($app.ExitCode))." }
        $peakWorkingSet = [Math]::Max($peakWorkingSet, $app.WorkingSet64)
        $peakPrivate = [Math]::Max($peakPrivate, $app.PrivateMemorySize64)
    }

    $cpu = 100 * ($app.TotalProcessorTime.TotalMilliseconds - $cpuStart) / $clock.Elapsed.TotalMilliseconds
    $results = [pscustomobject]@{
        WorkingSetMiB = [Math]::Round($peakWorkingSet / 1MB, 1)
        PrivateMemoryMiB = [Math]::Round($peakPrivate / 1MB, 1)
        CpuPercentOfOneCore = [Math]::Round($cpu, 2)
        SampleSeconds = [Math]::Round($clock.Elapsed.TotalSeconds, 1)
    }
    $results | Format-List

    if ($peakWorkingSet -gt 135MB -or $peakPrivate -gt 105MB -or $cpu -gt 2) {
        throw 'StillNotch exceeded its collapsed idle performance budget.'
    }
}
finally {
    if (!$app.HasExited) { Stop-Process -Id $app.Id }
    $app.Dispose()
}

