<#
.SYNOPSIS
Vergleicht die Werte von PoV Unique Jewels (Weg R und die Helfer, die PoV-Mods schreiben) zwischen der eingefrorenen 1.0.2
und dem aktuellen Stand, Byte fuer Byte, und misst die Zeit je Werte-Rechnung. Ohne Spiel.

.DESCRIPTION
- Baut test\vergleich\bin\Vergleich.exe (x64, .NET Framework 4). Jeder Lauf ist ein eigener Prozess mit genau einer
  PoVUniqueJewels.dll; PoV wird nur gelesen (7.2.1 aus downloads\, 7.0.2 aus server-baur), nichts wird gestartet.
- Werte: je PoV-Version schreibt jeder Stand eine Datei (out\werte-<pov>-<stand>.txt) mit jedem Mod, den die Mod an PoVs
  StatSet.AddAll uebergibt, und dem StatSet danach; Kommazahlen als Bitmuster. Gleich heisst: gleiche SHA256.
  Staende: alt (..\..\dist, 1.0.2), alt2 (derselbe Stand ein zweites Mal: Kontrolle, dass der Test selbst stabil ist),
  neu (dist-<Version>), neuref (derselbe mit Fast.Reference = Reflection wie 1.0.2).
- Zeit: out\zeit-<stand>.txt, gegen PoV 7.2.1, kuenstlicher Baum mit 4343 Knoten. .NET Framework, nicht Unity-Mono:
  nur das Verhaeltnis zaehlt.
- -NurAlt: nur die 1.0.2 (Kontrolle und Ausgangsmessung), solange es den neuen Stand noch nicht gibt.
- -OhneZeit: nur die Werte.
#>
[CmdletBinding()]
param([switch]$NurAlt, [switch]$OhneZeit, [string]$Neu)
$ErrorActionPreference = 'Stop'
$here = $PSScriptRoot
$tool = Split-Path -Parent (Split-Path -Parent $here)
$root = Split-Path -Parent (Split-Path -Parent $tool)

$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$mods = Get-Content (Join-Path $root 'Tools\mods.json') -Raw | ConvertFrom-Json
$bep = $mods.packages | Where-Object { $_.kind -eq 'bepinex' } | Select-Object -First 1
$core = Join-Path $root ("downloads\{0}-{1}-{2}\extracted\BepInExPack_Valheim\BepInEx\core" -f $bep.namespace, $bep.name, $bep.version)
$managed = Join-Path $root 'server\valheim_server_Data\Managed'
$pov = [ordered]@{
  '721' = Join-Path $root 'downloads\treextr-PathOfValheiman-7.2.1\extracted\plugins\PathOfValheiman\PathOfValheiman.dll'
  '702' = Join-Path $root 'server-baur\BepInEx\plugins\treextr-PathOfValheiman\PathOfValheiman\PathOfValheiman.dll'
}
$altDll = Join-Path $tool 'dist\Senfdeckel-PoVUniqueJewels\PoVUniqueJewels.dll'
$verLine = Select-String -Path (Join-Path $tool 'src\Plugin.cs') -Pattern 'PluginVersion\s*=\s*"([0-9.]+)"' | Select-Object -First 1
$neuDll = if ($Neu) { (Resolve-Path $Neu).Path } else { Join-Path $tool ("dist-{0}\Senfdeckel-PoVUniqueJewels\PoVUniqueJewels.dll" -f $verLine.Matches[0].Groups[1].Value) }
if (-not (Test-Path $altDll)) { throw "Fehlt: $altDll" }
if (-not $NurAlt -and -not (Test-Path $neuDll)) { throw "Fehlt: $neuDll (erst Build-PoVUniqueJewels.ps1) oder -NurAlt." }

$bin = Join-Path $here 'bin'; New-Item -ItemType Directory -Force $bin | Out-Null
$outDir = Join-Path $here 'out'; New-Item -ItemType Directory -Force $outDir | Out-Null
$exe = Join-Path $bin 'Vergleich.exe'
& $csc /nologo /target:exe /platform:x64 /optimize+ /codepage:65001 /warnaserror+ ("/out:" + $exe) ("/r:" + (Join-Path $core '0Harmony.dll')) `
    ("/r:" + (Join-Path $core 'BepInEx.dll')) ("/r:" + (Join-Path $managed 'UnityEngine.CoreModule.dll')) ("/r:" + (Join-Path $managed 'netstandard.dll')) `
    (Join-Path $here 'Vergleich.cs')
if ($LASTEXITCODE -ne 0) { throw 'Vergleich.exe nicht kompiliert.' }

Write-Host ("alt: {0}  {1}" -f (Get-FileHash $altDll -Algorithm SHA256).Hash, $altDll)
if (-not $NurAlt) { Write-Host ("neu: {0}  {1}" -f (Get-FileHash $neuDll -Algorithm SHA256).Hash, $neuDll) }

function Invoke-Lauf([string]$povDll, [string]$dll, [string]$mode, [string]$file, [string]$variant) {
  $dirs = @($core, $managed, (Split-Path -Parent $povDll)) -join ';'
  $log = [IO.Path]::ChangeExtension($file, '.log')
  $ErrorActionPreference = 'Continue'
  & $exe $dirs $povDll $dll $mode $file $variant 2>&1 | ForEach-Object { "$_" } | Set-Content $log -Encoding UTF8
  $code = $LASTEXITCODE
  $ErrorActionPreference = 'Stop'
  if ($code -ne 0) { Get-Content $log | Select-Object -First 12 | ForEach-Object { Write-Host "   $_" }; throw "Lauf fehlgeschlagen ($mode $variant): $log" }
  return $log
}

$fail = 0
foreach ($v in $pov.Keys) {
  $staende = [ordered]@{ 'alt' = @($altDll, 'auto'); 'alt2' = @($altDll, 'auto') }
  if (-not $NurAlt) { $staende['neu'] = @($neuDll, 'auto'); $staende['neuref'] = @($neuDll, 'referenz') }
  $hash = @{}
  foreach ($s in $staende.Keys) {
    $file = Join-Path $outDir ("werte-{0}-{1}.txt" -f $v, $s)
    $log = Invoke-Lauf $pov[$v] $staende[$s][0] 'dump' $file $staende[$s][1]
    $hash[$s] = (Get-FileHash $file -Algorithm SHA256).Hash
    $kopf = Get-Content $log | Where-Object { $_ -match '^Stand ' } | Select-Object -First 1
    $abd = Get-Content $log | Where-Object { $_ -match '^ABDECKUNG' } | Select-Object -First 1
    Write-Host ("[Werte PoV {0}, {1,-6}] {2}  {3:N0} Byte" -f $v, $s, $hash[$s], (Get-Item $file).Length)
    Write-Host "   $kopf"
    if ($s -eq 'alt') { Write-Host "   $abd" }
  }
  foreach ($s in $staende.Keys) {
    if ($s -eq 'alt') { continue }
    if ($hash[$s] -eq $hash['alt']) { Write-Host ("   gleich: {0} = alt" -f $s) }
    else { Write-Host ("   FAIL ungleich: {0} gegen alt (PoV {1})" -f $s, $v); $fail++ }
  }
}

if (-not $OhneZeit) {
  $staende = [ordered]@{ 'alt' = @($altDll, 'auto') }
  if (-not $NurAlt) { $staende['neu'] = @($neuDll, 'auto'); $staende['neuref'] = @($neuDll, 'referenz') }
  foreach ($s in $staende.Keys) {
    $file = Join-Path $outDir ("zeit-{0}.txt" -f $s)
    [void](Invoke-Lauf $pov['721'] $staende[$s][0] 'bench' $file $staende[$s][1])
    Write-Host "[Zeit, $s]"
    Get-Content $file | ForEach-Object { Write-Host "   $_" }
  }
}
if ($fail -gt 0) { Write-Host "Ungleiche Staende: $fail"; exit 1 } else { Write-Host 'Werte gleich in allen Vergleichen.' }
