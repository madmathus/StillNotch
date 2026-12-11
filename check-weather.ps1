param(
    [string]$Executable = (Join-Path $PSScriptRoot 'dist\StillNotch.exe'),
    [switch]$Live
)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Web.Extensions
$binary = (Resolve-Path -LiteralPath $Executable).Path
$assembly = [Reflection.Assembly]::LoadFile($binary)
$weather = $assembly.GetType('StillNotch.Weather', $true)
$static = [Reflection.BindingFlags]'Static,NonPublic'
$instance = [Reflection.BindingFlags]'Instance,NonPublic'
$serializer = New-Object System.Web.Script.Serialization.JavaScriptSerializer

# Deserialize with the same generic overload as the app. Nested arrays are ArrayList on .NET Framework.
$deserialize = $serializer.GetType().GetMethods() | Where-Object {
    $_.Name -eq 'Deserialize' -and $_.IsGenericMethodDefinition
}
$deserialize = $deserialize.MakeGenericMethod([Collections.Generic.Dictionary[string, object]])
$zipJson = '{"post code":"90210","places":[{"place name":"Beverly Hills","longitude":"-118.4065","latitude":"34.0901"}]}'
$zipPayload = $deserialize.Invoke($serializer, @($zipJson))
$location = $weather.GetMethod('ParseLocation', $static).Invoke($null, @($zipPayload))
$place = $location.GetType().GetField('Place', $instance).GetValue($location)
$latitude = $location.GetType().GetField('Latitude', $instance).GetValue($location)
if ($place -ne 'Beverly Hills' -or [Math]::Abs($latitude - 34.0901) -gt 0.00001) {
    throw 'ZIP lookup parsing returned the wrong location.'
}
$forecastJson = '{"current":{"temperature_2m":62.1,"weather_code":0},"daily":{"time":["2026-12-10","2026-12-11","2026-12-12"],"weather_code":[0,61,3],"temperature_2m_max":[65.2,61.8,56],"temperature_2m_min":[45,44.2,40],"precipitation_probability_max":[0,85,null]}}'
$forecastPayload = $deserialize.Invoke($serializer, @($forecastJson))
$reading = $weather.GetMethod('ParseReading', $static).Invoke($null, @($forecastPayload, $place))
if ($reading.GetType().GetField('Condition', $instance).GetValue($reading) -ne 'Clear') {
    throw 'Weather parsing returned the wrong condition.'
}
$days = $reading.GetType().GetField('Forecast', $instance).GetValue($reading)
if ($days.Count -ne 3 -or
    $days[0].GetType().GetField('RainChance', $instance).GetValue($days[0]) -ne '0%' -or
    $days[1].GetType().GetField('RainChance', $instance).GetValue($days[1]) -ne '85%' -or
    $days[1].GetType().GetField('Condition', $instance).GetValue($days[1]) -ne 'Rain') {
    throw 'Weather parsing returned an incorrect three-day forecast.'
}
Write-Output 'ZIP, current weather, and three-day forecast parsing passed.'

if ($Live) {
    $directory = Join-Path ([IO.Path]::GetTempPath()) ('StillNotch-weather-' + [Guid]::NewGuid())
    try {
        $service = $weather.GetConstructor($instance, $null, [type[]]@([string]), $null).Invoke(
            [object[]]@($directory.PSObject.BaseObject))
        $reading = $weather.GetMethod('Read', $instance).Invoke($service, @('90210'))
        $place = $reading.GetType().GetField('Place', $instance).GetValue($reading)
        $days = $reading.GetType().GetField('Forecast', $instance).GetValue($reading)
        if ($place -ne 'Beverly Hills' -or $days.Count -ne 3) {
            throw 'The live weather lookup returned the wrong place or did not return three forecast days.'
        }
        Write-Output 'Live three-day forecast passed with both providers.'
    }
    catch {
        if ($_.Exception.GetBaseException() -is [Net.WebException]) {
            Write-Warning 'The runner could not reach a weather provider. The weather parsing check still passed.'
        }
        else { throw }
    }
    finally {
        $savedZip = Join-Path $directory 'weather-zip.txt'
        if (Test-Path -LiteralPath $savedZip) { Remove-Item -LiteralPath $savedZip }
        if (Test-Path -LiteralPath $directory) { Remove-Item -LiteralPath $directory }
    }
}

