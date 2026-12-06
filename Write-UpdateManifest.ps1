param(
    [Parameter(Mandatory=$true)][string]$AssemblyPath,
    [Parameter(Mandatory=$true)][string]$LoaderDirectory
)
$ErrorActionPreference = 'Stop'
foreach ($name in @('Mono.Cecil.dll', '0Harmony.dll', 'SNSRModLoader.dll')) {
    [void][Reflection.Assembly]::LoadFrom((Join-Path $LoaderDirectory $name))
}
$AssemblyPath = [IO.Path]::GetFullPath($AssemblyPath)
$warnings = New-Object 'System.Collections.Generic.List[string]'
$plugins = [SNSRModLoader.Discovery]::Scan([IO.Path]::GetDirectoryName($AssemblyPath), [SNSRModLoader.GameVersion]::September2018,
    [Action[string]]{ param($message) $warnings.Add($message) })
if ($warnings.Count) { throw ($warnings -join '; ') }
$info = @($plugins | Where-Object Path -eq $AssemblyPath)
if ($info.Count -ne 1 -or $info[0].Id -ne 'ItsFrosti.SpeedrunRandomizer' -or -not $info[0].AutomaticUpdate) { throw 'Invalid updater registration.' }
$info = $info[0]
$expectedUrl = "https://raw.githubusercontent.com/$($info.UpdateRepository)/main/dist/mod-updates.xml"
if ($info.UpdateRepository -ne 'ItsFrostyYo/SubnauticaSpeedrunRandomizer' -or $info.UpdateManifestUrl -ne $expectedUrl) { throw 'Invalid updater hosting metadata.' }
$assembly = [Mono.Cecil.AssemblyDefinition]::ReadAssembly($AssemblyPath)
try {
    $sdk = @($assembly.MainModule.AssemblyReferences | Where-Object Name -eq 'SNSRModLoader')
    if ($sdk.Count -ne 1) { throw 'Cannot determine the referenced loader SDK version.' }
    $minimumLoader = $sdk[0].Version.ToString(3)
}
finally { $assembly.Dispose() }
[xml]$manifest = '<modUpdate schemaVersion="1" />'
$manifest.modUpdate.SetAttribute('id', $info.Id)
$manifest.modUpdate.SetAttribute('version', $info.Version)
$manifest.modUpdate.SetAttribute('minimumLoaderVersion', $minimumLoader)
$manifest.modUpdate.SetAttribute('sha256', $info.Sha256)
$manifest.modUpdate.SetAttribute('url', "https://github.com/$($info.UpdateRepository)/releases/download/v$($info.Version)/SubnauticaSpeedrunRandomizer.dll")
foreach ($versionTarget in $info.Targets) {
    $element = $manifest.CreateElement('target')
    $element.SetAttribute('version', $versionTarget.ToString())
    [void]$manifest.modUpdate.AppendChild($element)
}
$path = Join-Path ([IO.Path]::GetDirectoryName($AssemblyPath)) 'mod-updates.xml'
$manifest.Save($path)
Write-Host "Generated mod-updates.xml for v$($info.Version) ($($info.Sha256))."
