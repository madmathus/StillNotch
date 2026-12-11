param(
    [Parameter(Mandatory = $true)]
    [ValidatePattern('^[a-zA-Z0-9-]+/[a-zA-Z0-9_.-]+$')]
    [string]$Repository,
    [string]$WorkerExecutable
)

$ErrorActionPreference = 'Stop'
if ($WorkerExecutable) {
    $assembly = [Reflection.Assembly]::LoadFile($WorkerExecutable)
    $updates = $assembly.GetType('StillNotch.Updates', $true)
    $update = $updates.GetMethod('Download', [Reflection.BindingFlags]'Static,NonPublic').Invoke($null, @())
    if ($null -eq $update) { throw 'No update was offered to the older test version.' }
    $update.GetType().GetMethod('Start', [Reflection.BindingFlags]'Instance,NonPublic').Invoke($update, @($false))
    return
}

$directory = Join-Path ([IO.Path]::GetTempPath()) ('StillNotch-updater-' + [Guid]::NewGuid())
$desktopPowerShell = Join-Path $env:WINDIR 'System32\WindowsPowerShell\v1.0\powershell.exe'
$latest = Invoke-RestMethod -Uri "https://api.github.com/repos/$Repository/releases/latest" -UserAgent StillNotch-CI
$asset = $latest.assets | Where-Object name -EQ 'StillNotch.exe' | Select-Object -First 1
if ($asset.digest -notmatch '^sha256:([0-9a-fA-F]{64})$') { throw 'The latest release has no verified Windows asset.' }
$expectedHash = $Matches[1]
try {
    $exe = (& (Join-Path $PSScriptRoot 'build.ps1') -Version '0.0.0' -Repository $Repository -OutDir $directory).FullName
    & $desktopPowerShell -NoProfile -NonInteractive -File $PSCommandPath -Repository $Repository -WorkerExecutable $exe
    if ($LASTEXITCODE -ne 0) { throw "The production updater could not stage the release ($LASTEXITCODE)." }

    $watch = [Diagnostics.Stopwatch]::StartNew()
    do {
        Start-Sleep -Milliseconds 250
        try { $hash = (Get-FileHash -LiteralPath $exe -Algorithm SHA256).Hash }
        catch { $hash = '' }
    } until ($hash -eq $expectedHash -or $watch.Elapsed.TotalSeconds -ge 15)
    if ($hash -ne $expectedHash) { throw 'The updater did not replace the older executable with the published asset.' }
    $version = [Reflection.AssemblyName]::GetAssemblyName($exe).Version.ToString(3)
    if ("v$version" -ne $latest.tag_name) { throw "The updated executable has the wrong version ($version)." }
    Write-Output "Downloaded and installed $($latest.tag_name) from GitHub. The installed SHA-256 matches the release."
}
finally {
    if ((Split-Path -Parent $directory) -eq [IO.Path]::GetTempPath().TrimEnd('\') -and
        (Split-Path -Leaf $directory) -match '^StillNotch-updater-[0-9a-f-]{36}$' -and
        (Test-Path -LiteralPath $directory)) {
        Remove-Item -LiteralPath $directory -Recurse -Force -ErrorAction SilentlyContinue
    }
}

