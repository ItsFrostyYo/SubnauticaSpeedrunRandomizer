param(
    [string]$GameDirectory = 'C:\Program Files (x86)\Steam\steamapps\common\Subnautica2018',
    [string]$LoaderDirectory,
    [switch]$Install
)

$ErrorActionPreference = 'Stop'
if (-not $LoaderDirectory) { $LoaderDirectory = Join-Path $GameDirectory 'Mods\Loader' }
$project = Join-Path $PSScriptRoot 'SubnauticaSpeedrunRandomizer.csproj'
$buildArguments = @('build', $project, '-c', 'Release', '--nologo',
    "-p:GameDirectory=$GameDirectory", "-p:LoaderDirectory=$LoaderDirectory")
& dotnet @buildArguments
if ($LASTEXITCODE -ne 0) { throw 'Build failed.' }

# Use the loader's own discovery and game detection instead of duplicating its rules.
foreach ($assembly in @('Mono.Cecil.dll', '0Harmony.dll', 'SNSRModLoader.dll')) {
    [void][Reflection.Assembly]::LoadFrom((Join-Path $LoaderDirectory $assembly))
}
$gameAssembly = Join-Path $GameDirectory 'Subnautica_Data\Managed\Assembly-CSharp.dll'
if ([SNSRModLoader.Registry]::Detect($gameAssembly) -ne [SNSRModLoader.GameVersion]::September2018) {
    throw 'The game assembly does not match the loader-registered September 2018 build.'
}
$dll = Join-Path $PSScriptRoot 'dist\SubnauticaSpeedrunRandomizer.dll'
$warnings = New-Object 'System.Collections.Generic.List[string]'
$plugins = [SNSRModLoader.Discovery]::Scan((Split-Path $dll), [SNSRModLoader.GameVersion]::September2018,
    [Action[string]]{ param($message) $warnings.Add($message) })
if ($warnings.Count -ne 0) { throw "Loader discovery warnings: $($warnings -join '; ')" }
$plugin = @($plugins | Where-Object Path -eq $dll)
if ($plugin.Count -ne 1 -or $plugin[0].Id -ne 'ItsFrosti.SpeedrunRandomizer' -or
    $plugin[0].Targets.Length -ne 1 -or $plugin[0].Targets[0] -ne [SNSRModLoader.GameVersion]::September2018) {
    throw 'Built DLL did not pass loader metadata validation.'
}
Write-Host "Validated $($plugin[0].Name) v$($plugin[0].Version) for September 2018."
Write-Host "DLL: $dll"
Write-Host "SHA256: $($plugin[0].Sha256)"

# The project regenerates this even for a plain dotnet build.
[xml]$manifest = Get-Content -LiteralPath (Join-Path $PSScriptRoot 'dist/mod-updates.xml') -Raw
if ($manifest.modUpdate.sha256 -ne $plugin[0].Sha256 -or $manifest.modUpdate.version -ne $plugin[0].Version) {
    throw 'Generated update manifest does not match the validated DLL.'
}

if ($Install) {
    $targetGame = [IO.Path]::GetFullPath($GameDirectory).TrimEnd('\')
    $runningGame = Get-Process -Name Subnautica -ErrorAction SilentlyContinue | Where-Object {
        -not $_.Path -or [IO.Path]::GetDirectoryName($_.Path) -eq $targetGame
    }
    if ($runningGame) { throw 'Close this Subnautica installation before installing the DLL.' }
    $modsDirectory = Join-Path $GameDirectory 'Mods'
    if (-not (Test-Path -LiteralPath (Join-Path $modsDirectory 'Loader\SNSRModLoader.dll'))) {
        throw 'Install SNSRModLoader in the target game before installing the mod.'
    }
    Copy-Item -LiteralPath $dll -Destination (Join-Path $modsDirectory 'SubnauticaSpeedrunRandomizer.dll') -Force
    Write-Host "Installed into $modsDirectory"
}
