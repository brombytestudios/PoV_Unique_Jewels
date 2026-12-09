<#
.SYNOPSIS
Offline-Test von PoV Unique Jewels gegen PoV 7.0.2 und 7.2.1, je ohne und mit PoV Cluster Jewels.

.DESCRIPTION
- Baut mit -Build zuerst das Plugin (Build-PoVUniqueJewels.ps1), dann immer test\bin\UniqueJewelsTest.exe (x64, .NET 4).
- Laedt PoV nur aus den installierten Kopien bzw. dem entpackten Download (nur lesend, nur in diesem Testprozess):
  7.0.2 aus server-baur, 7.2.1 aus downloads\treextr-PathOfValheiman-7.2.1\extracted. server-pov721/client-pov721 nie.
- Volle Ausgabe je Lauf in test\out\<lauf>.txt; auf der Konsole nur Ergebnis-, FAIL- und SKIP-Zeilen.
- -Only: Testnamen (Komma-Liste, * erlaubt), z. B. -Only RefsResolve oder -Only 'Defs*,PoolWeightSum'.
- -Runs: Auswahl der Laeufe (702, 721, 702c, 721c; c = mit Cluster Jewels). Standard: alle vier.
  Seit 08.12.2026 zusaetzlich waehlbar: 730, 740, 730c, 740c (PoV 7.3.0 und 7.4.0 aus downloads\, nur gelesen)
  und 750, 750c (PoV 7.5.0 aus _vorabpruefung\pov750, nur gelesen), 751, 751c (PoV 7.5.1 aus downloads\, seit 09.12.2026).
- Geprueft wird dist-<Version>\Senfdeckel-PoVUniqueJewels\PoVUniqueJewels.dll (<Version> = PluginVersion in src\Plugin.cs).
  -Dll: eine andere DLL, z. B. die eingefrorene 1.0.2 in ..\dist (Tests, die es erst seit 1.0.3 gibt, mit -Only aussparen).
- Vergleich der Werte gegen 1.0.2 und Zeitmessung: test\vergleich\Run-Vergleich.ps1.
#>
[CmdletBinding()]
param([string]$Only = '*', [string[]]$Runs = @('702', '721', '702c', '721c'), [switch]$Build, [string]$Dll)
$ErrorActionPreference = 'Stop'
$here = $PSScriptRoot
$tool = Split-Path -Parent $here
$root = Split-Path -Parent (Split-Path -Parent $tool)
if ($Build) { & (Join-Path $tool 'Build-PoVUniqueJewels.ps1') | Out-Null }

$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$mods = Get-Content (Join-Path $root 'Tools\mods.json') -Raw | ConvertFrom-Json
$bep = $mods.packages | Where-Object { $_.kind -eq 'bepinex' } | Select-Object -First 1
$core = Join-Path $root ("downloads\{0}-{1}-{2}\extracted\BepInExPack_Valheim\BepInEx\core" -f $bep.namespace, $bep.name, $bep.version)
$managed = Join-Path $root 'server\valheim_server_Data\Managed'
$pov = @{
  '702' = Join-Path $root 'server-baur\BepInEx\plugins\treextr-PathOfValheiman\PathOfValheiman\PathOfValheiman.dll'
  '721' = Join-Path $root 'downloads\treextr-PathOfValheiman-7.2.1\extracted\plugins\PathOfValheiman\PathOfValheiman.dll'
  '730' = Join-Path $root 'downloads\treextr-PathOfValheiman-7.3.0\extracted\plugins\PathOfValheiman\PathOfValheiman.dll'
  '740' = Join-Path $root 'downloads\treextr-PathOfValheiman-7.4.0\extracted\plugins\PathOfValheiman\PathOfValheiman.dll'
  '750' = Join-Path $root '_vorabpruefung\pov750\plugins\PathOfValheiman\PathOfValheiman.dll'
  '751' = Join-Path $root 'downloads\treextr-PathOfValheiman-7.5.1\extracted\plugins\PathOfValheiman\PathOfValheiman.dll'   # 09.12.2026 (pov751-suiten)
}
$clusterDll = Join-Path $root 'Tools\PoVClusterJewels\dist-pov7\Senfdeckel-PoVClusterJewels\PoVClusterJewels.dll'
$verLine = Select-String -Path (Join-Path $tool 'src\Plugin.cs') -Pattern 'PluginVersion\s*=\s*"([0-9.]+)"' | Select-Object -First 1
$ourDll = if ($Dll) { (Resolve-Path $Dll).Path } else { Join-Path $tool ("dist-{0}\Senfdeckel-PoVUniqueJewels\PoVUniqueJewels.dll" -f $verLine.Matches[0].Groups[1].Value) }
if (-not (Test-Path $ourDll)) { throw "Plugin fehlt: $ourDll (erst Build-PoVUniqueJewels.ps1 oder -Build)." }

$bin = Join-Path $here 'bin'; New-Item -ItemType Directory -Force $bin | Out-Null
$outDir = Join-Path $here 'out'; New-Item -ItemType Directory -Force $outDir | Out-Null
$exe = Join-Path $bin 'UniqueJewelsTest.exe'
$tests = @(Get-ChildItem $here -Filter '*.cs' | ForEach-Object { $_.FullName })
& $csc /nologo /target:exe /platform:x64 /codepage:65001 ("/out:" + $exe) ("/r:" + (Join-Path $core '0Harmony.dll')) ("/r:" + (Join-Path $core 'BepInEx.dll')) `
    ("/r:" + (Join-Path $core 'MonoMod.Utils.dll')) ("/r:" + (Join-Path $core 'Mono.Cecil.dll')) ("/r:" + (Join-Path $managed 'UnityEngine.CoreModule.dll')) ("/r:" + (Join-Path $managed 'netstandard.dll')) ("/r:" + (Join-Path $managed 'assembly_valheim.dll')) `
    '/r:System.Web.Extensions.dll' '/r:System.Drawing.dll' @tests
if ($LASTEXITCODE -ne 0) { throw 'Test-Exe nicht kompiliert.' }

Write-Host ("Plugin: {0}  {1}" -f (Get-FileHash $ourDll -Algorithm SHA256).Hash, $ourDll)
$fail = 0
foreach ($r in $Runs) {
  $ver = $r.Substring(0, 3); $withCluster = $r.EndsWith('c')
  $povDll = $pov[$ver]
  $dirs = @($core, $managed, (Split-Path -Parent $povDll)) -join ';'
  $cl = if ($withCluster) { $clusterDll } else { '-' }
  $log = Join-Path $outDir ("$r.txt")
  & $exe $dirs $povDll $ourDll $cl $Only *> $log
  $code = $LASTEXITCODE
  if ($code -ne 0) { $fail++ }
  Write-Host ("[{0}] Exit {1}" -f $r, $code)
  Get-Content $log | Where-Object { $_ -match '^(ERGEBNIS|FAIL|SKIP|FEHLER)' } | Select-Object -First 40 | ForEach-Object { Write-Host "   $_" }
}
if ($fail -gt 0) { Write-Host "Fehlgeschlagene Laeufe: $fail"; exit 1 } else { Write-Host 'Alle Laeufe gruen.' }
