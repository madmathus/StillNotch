param(
    [ValidatePattern('^\d+\.\d+\.\d+$')]
    [string]$Version = '1.0.0',
    [ValidatePattern('^[a-zA-Z0-9-]+/[a-zA-Z0-9_.-]+$|^$')]
    [string]$Repository = 'madmathus/StillNotch',
    [string]$OutDir = (Join-Path $PSScriptRoot 'dist')
)

$ErrorActionPreference = 'Stop'
$framework = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$wpf = Join-Path $framework 'WPF'
$winMetadata = Join-Path $env:WINDIR 'System32\WinMetadata'
$compiler = Join-Path $framework 'csc.exe'
$executable = Join-Path (New-Item -ItemType Directory -Force -Path $OutDir).FullName 'StillNotch.exe'
$generated = Join-Path $OutDir 'BuildInfo.g.cs'

@"
using System.Reflection;
using System.Runtime.Versioning;
[assembly: AssemblyTitle("StillNotch")]
[assembly: AssemblyProduct("StillNotch")]
[assembly: AssemblyDescription("Windows desktop appearance controls")]
[assembly: AssemblyVersion("$Version.0")]
[assembly: AssemblyFileVersion("$Version.0")]
[assembly: TargetFramework(".NETFramework,Version=v4.8")]
namespace StillNotch
{
    internal static class ReleaseChannel
    {
        internal const string Repository = "$Repository";
    }
}
"@ | Set-Content -LiteralPath $generated -Encoding UTF8

$references = @(
    (Join-Path $wpf 'WindowsBase.dll')
    (Join-Path $wpf 'PresentationCore.dll')
    (Join-Path $wpf 'PresentationFramework.dll')
    (Join-Path $wpf 'UIAutomationTypes.dll')
    (Join-Path $framework 'System.Web.Extensions.dll')
    (Join-Path $framework 'System.Xaml.dll')
    (Join-Path $framework 'System.Management.dll')
    (Join-Path $framework 'System.Windows.Forms.dll')
    (Join-Path $framework 'System.Runtime.dll')
    (Join-Path $framework 'System.Runtime.WindowsRuntime.dll')
    (Join-Path $winMetadata 'Windows.Foundation.winmd')
    (Join-Path $winMetadata 'Windows.Media.winmd')
    (Join-Path $winMetadata 'Windows.Storage.winmd')
)
$sources = (Get-ChildItem -LiteralPath (Join-Path $PSScriptRoot 'src') -Filter '*.cs').FullName
try {
    & $compiler /nologo /warnaserror /optimize+ /utf8output /codepage:65001 /target:winexe /platform:anycpu "/out:$executable" "/win32manifest:$PSScriptRoot\app.manifest" ($references | ForEach-Object { "/r:$_" }) $sources $generated
    if ($LASTEXITCODE -ne 0) { throw "Compilation failed ($LASTEXITCODE)." }
} finally {
    Remove-Item -LiteralPath $generated -ErrorAction SilentlyContinue
}
Get-Item -LiteralPath $executable

