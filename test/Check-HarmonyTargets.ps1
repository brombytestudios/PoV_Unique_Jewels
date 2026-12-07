<#
  Nur lesend (Mono.Cecil): prueft, dass jede Methode, die PoV Unique Jewels per Harmony patcht, in PoV 7.0.2, PoV 7.2.1 und
  im Valheim-Build (Server und, falls vorhanden, ein Test-Client) mit der erwarteten Signatur existiert.
  Ausgabe: eine Zeile je Ziel und Stand, am Ende "ERGEBNIS: n Ziele, m FEHLT". Exit-Code 1 bei Fehlern.
#>
param([string]$Root = (Resolve-Path (Join-Path $PSScriptRoot '..\..\..')).Path)
$ErrorActionPreference = 'Stop'
Add-Type -Path (Join-Path $Root 'server\BepInEx\core\Mono.Cecil.dll')

$pov = [ordered]@{
  '7.0.2' = Join-Path $Root 'server-baur\BepInEx\plugins\treextr-PathOfValheiman\PathOfValheiman\PathOfValheiman.dll'
  '7.2.1' = Join-Path $Root 'downloads\treextr-PathOfValheiman-7.2.1\extracted\plugins\PathOfValheiman\PathOfValheiman.dll'
}
$valheim = [ordered]@{ 'server' = Join-Path $Root 'server\valheim_server_Data\Managed\assembly_valheim.dll' }
$client = Get-ChildItem $Root -Directory -Filter 'client-*' | Where-Object { $_.Name -notmatch 'pov721' } |
          ForEach-Object { Join-Path $_.FullName 'valheim_Data\Managed\assembly_valheim.dll' } | Where-Object { Test-Path $_ } | Select-Object -First 1
if ($client) { $valheim['client'] = $client }

# Typ, Methode, Parameter (Typnamen ohne Namespace), Quelle
$targets = @(
  @('PassiveTree.Loot.UniqueItems', 'Read', 'Dictionary`2,List`1', 'pov'),
  @('PassiveTree.Loot.UniqueItems', 'Roll', 'Def,Int32', 'pov'),
  @('PassiveTree.GemEffects', 'AddStats', 'StatSet,Progress', 'pov'),
  @('PassiveTree.Resistances', 'Cap', 'StatSet,Subject', 'pov'),
  @('PassiveTree.EventGains', 'Fire', 'Trigger,StatSet', 'pov'),
  @('Character', 'ApplyDamage', 'HitData,Boolean,Boolean,DamageModifier', 'valheim'),
  @('Character', 'Stagger', 'Vector3', 'valheim'),
  @('Humanoid', 'BlockAttack', 'HitData,Character', 'valheim'),
  @('Terminal', 'InitTerminal', '', 'valheim')
)

$n = 0; $bad = 0
foreach ($t in $targets) {
  $set = if ($t[3] -eq 'pov') { $pov } else { $valheim }
  foreach ($k in $set.Keys) {
    $n++
    $mod = [Mono.Cecil.ModuleDefinition]::ReadModule($set[$k])
    $ty = $mod.GetTypes() | Where-Object { $_.FullName -eq $t[0] } | Select-Object -First 1
    $hits = @()
    if ($ty) { $hits = @($ty.Methods | Where-Object { $_.Name -eq $t[1] -and ((@($_.Parameters | ForEach-Object { $_.ParameterType.Name }) -join ',') -eq $t[2]) }) }
    if ($hits.Count -eq 1) { '  ok    {0}::{1}({2}) [{3}]' -f $t[0], $t[1], $t[2], $k }
    else { $bad++; '  FEHLT {0}::{1}({2}) [{3}] ({4} Treffer)' -f $t[0], $t[1], $t[2], $k, $hits.Count }
  }
}
"ERGEBNIS: $n Ziele, $bad FEHLT"
if ($bad -gt 0) { exit 1 }
