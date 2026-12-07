<#
.SYNOPSIS
Baut das Plugin "PoV Unique Jewels" nach Tools\PoVUniqueJewels\dist-<Version>\Senfdeckel-PoVUniqueJewels\.

.DESCRIPTION
- Kompiliert alle src\*.cs mit dem in Windows enthaltenen csc.exe (.NET Framework 4, C# 5), wie die anderen eigenen Plugins.
- Referenzen: BepInEx.dll und 0Harmony.dll aus dem BepInExPack in downloads\ (Version laut Tools\mods.json),
  assembly_valheim.dll und UnityEngine-Dateien aus server\valheim_server_Data\Managed.
  Path of Valheiman wird nicht referenziert, das Plugin spricht es zur Laufzeit per Reflection an.
- Bettet je Juwel zwei Bilder ein (gezeichnet mit Tools\PoVIconForge), wie PoV: icons\sfu-<key>.png (Inventar) als
  SFUniqueJewels.icon.<key>.png und icons\sfs-<key>.png (Sockel im Baum) als SFUniqueJewels.socket.<key>.png.
  -RequireIcons bricht ab, wenn nicht je genau 67 Bilder da sind (Pflicht fuer einen Ausgabe-Bau).
- Ergebnis: dist-<Version>\Senfdeckel-PoVUniqueJewels\PoVUniqueJewels.dll und dist-<Version>\Senfdeckel-PoVUniqueJewels.sha256.txt.
  <Version> ist PluginVersion aus src\Plugin.cs. Gehoert nach BepInEx\plugins\Senfdeckel-PoVUniqueJewels\ bei allen Spielern
  und auf dem Server.
- dist\ ist seit 1.0.3 eingefroren (1.0.2, live mit Version 2.0.0, Quelle in linie-1.0.2\): dieses Skript schreibt dort nie hin.
  -DistDir waehlt einen anderen Ausgabeordner (statt dist-<Version>), ebenfalls nie dist\.

.EXAMPLE
.\Tools\PoVUniqueJewels\Build-PoVUniqueJewels.ps1
.\Tools\PoVUniqueJewels\Build-PoVUniqueJewels.ps1 -RequireIcons
#>
[CmdletBinding()]
param([switch]$RequireIcons, [string]$DistDir)
$ErrorActionPreference = 'Stop'
$here = $PSScriptRoot
$root = Split-Path -Parent (Split-Path -Parent $here)
$src = Join-Path $here 'src'
$verLine = Select-String -Path (Join-Path $src 'Plugin.cs') -Pattern 'PluginVersion\s*=\s*"([0-9.]+)"' | Select-Object -First 1
if (-not $verLine) { throw 'PluginVersion in src\Plugin.cs nicht gefunden.' }
$version = $verLine.Matches[0].Groups[1].Value
$distDir = if ($DistDir) { $DistDir } else { Join-Path $here ("dist-" + $version) }
$frozen = [IO.Path]::GetFullPath((Join-Path $here 'dist')).TrimEnd('\')
if ([IO.Path]::GetFullPath($distDir).TrimEnd('\') -ieq $frozen) { throw 'dist\ ist eingefroren (1.0.2). Ausgabe nur nach dist-<Version>\ oder -DistDir.' }
$out = Join-Path $distDir 'Senfdeckel-PoVUniqueJewels'

$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path $csc)) { $csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe' }
if (-not (Test-Path $csc)) { throw 'csc.exe (.NET Framework 4) nicht gefunden.' }

$mods = Get-Content (Join-Path $root 'Tools\mods.json') -Raw | ConvertFrom-Json
$bep = $mods.packages | Where-Object { $_.kind -eq 'bepinex' } | Select-Object -First 1
$core = Join-Path $root ("downloads\{0}-{1}-{2}\extracted\BepInExPack_Valheim\BepInEx\core" -f $bep.namespace, $bep.name, $bep.version)
foreach ($n in 'BepInEx.dll', '0Harmony.dll') { if (-not (Test-Path (Join-Path $core $n))) { throw "$n fehlt in $core. Erst Tools\Install-Mods.ps1 -DownloadOnly." } }
$managed = Join-Path $root 'server\valheim_server_Data\Managed'
$gameRefs = @('assembly_valheim.dll', 'assembly_utils.dll', 'UnityEngine.dll', 'UnityEngine.CoreModule.dll', 'UnityEngine.ImageConversionModule.dll', 'netstandard.dll') | ForEach-Object { Join-Path $managed $_ } | Where-Object { Test-Path $_ }
foreach ($n in 'assembly_valheim.dll', 'UnityEngine.CoreModule.dll') { if (-not ($gameRefs | Where-Object { $_ -like "*\$n" })) { throw "$n fehlt in $managed." } }

$iconDir = Join-Path $here 'icons'
$icons = @(if (Test-Path $iconDir) { Get-ChildItem $iconDir -Filter 'sfu-*.png' | Sort-Object Name })
$sockets = @(if (Test-Path $iconDir) { Get-ChildItem $iconDir -Filter 'sfs-*.png' | Sort-Object Name })
if ($RequireIcons -and ($icons.Count -ne 67 -or $sockets.Count -ne 67)) { throw "Erwartet je 67 Bilder icons\sfu-*.png und icons\sfs-*.png, gefunden $($icons.Count) und $($sockets.Count). Erst Tools\PoVIconForge." }
$resArgs = @($icons | ForEach-Object { '/resource:{0},SFUniqueJewels.icon.{1}.png' -f $_.FullName, $_.BaseName.Substring(4) }) +
           @($sockets | ForEach-Object { '/resource:{0},SFUniqueJewels.socket.{1}.png' -f $_.FullName, $_.BaseName.Substring(4) })

$sources = @(Get-ChildItem $src -Filter '*.cs' | Sort-Object Name | ForEach-Object { $_.FullName })
if ($sources.Count -eq 0) { throw "Keine Quellen in $src." }

if (Test-Path $out) { Remove-Item $out -Recurse -Force }
New-Item -ItemType Directory -Force $out | Out-Null

$dll = Join-Path $out 'PoVUniqueJewels.dll'
$refArgs = @(("/r:" + (Join-Path $core 'BepInEx.dll')), ("/r:" + (Join-Path $core '0Harmony.dll')), '/r:System.dll', '/r:System.Core.dll') +
           ($gameRefs | ForEach-Object { "/r:$_" })
& $csc /nologo /target:library /platform:anycpu /optimize+ /codepage:65001 /warnaserror+ ("/out:" + $dll) @refArgs @resArgs @sources
if ($LASTEXITCODE -ne 0) { throw 'Kompilieren fehlgeschlagen.' }

$lines = foreach ($f in Get-ChildItem $out -File) { '{0}  {1}  {2} Byte' -f (Get-FileHash $f.FullName -Algorithm SHA256).Hash, $f.Name, $f.Length }
$lines | Set-Content (Join-Path $distDir 'Senfdeckel-PoVUniqueJewels.sha256.txt') -Encoding ASCII
$lines | ForEach-Object { Write-Host $_ }
Write-Host "Gebaut: Version $version nach $out ($($sources.Count) Quellen, $($icons.Count) Inventar- und $($sockets.Count) Sockelbilder, BepInEx $($bep.version))"
