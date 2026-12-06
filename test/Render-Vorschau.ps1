<#
  Vorschau der 67 Unique-Juwele aus dem Blender-Lauf (Tools\PoVJewelBlender\out\64, oder -Dir): je Juwel das Inventarbild
  (sfu-<key>, links) und das Sockelbild im Baum (sfs-<key>, rechts), 64 x 64, hier vergroessert; nach Themengruppe
  (Farbe in JewelDefs.cs), mit Namen.
  -PovDir: Ordner mit PoVs eigenen Juwelbildern (PassiveTree.jewel.<name>.png in inv\, PassiveTree.jewel.socket.<name>.png
  in sock\, nur gelesen) fuer eine Vergleichsreihe; ohne -PovDir entfaellt sie.
  Ausgabe: test\vorschau.png (oder -Out).
#>
param([string]$Out = (Join-Path $PSScriptRoot 'vorschau.png'), [string]$PovDir, [string]$Dir)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
$root = (Resolve-Path (Join-Path $PSScriptRoot '..\..\..')).Path
$forge = if ($Dir) { $Dir } else { Join-Path $root 'Tools\PoVJewelBlender\out\64' }
$defs = Get-Content (Join-Path $root 'Tools\PoVUniqueJewels\src\JewelDefs.cs') -Encoding UTF8 |
  Select-String 'D\("([^"]+)", ''(\w)'', (\w+), (\w+), ("?[\w]+"?), (\w+),' | ForEach-Object {
    $g = $_.Matches[0].Groups
    # Umlaute als Zeichencodes: PowerShell 5.1 liest dieses Skript ohne BOM als ANSI
    $key = ($g[1].Value -replace [char]0xF6, 'o' -replace [char]0xE4, 'a' -replace [char]0xFC, 'u') -replace '[^A-Za-z0-9]', ''
    [pscustomobject]@{ Name = $g[1].Value; Key = $key.ToLowerInvariant(); Tint = $g[6].Value; Corrupt = $g[4].Value -eq 'K'; Radius = $g[3].Value }
  }
$groups = [ordered]@{ Str = 'Staerke'; Dex = 'Geschick'; Int = 'Intelligenz'; Fire = 'Feuer'; Frost = 'Frost'; Storm = 'Blitz'
  Aura = 'Auren'; Guard = 'Abwehr'; Rune = 'Rune Shield'; Blood = 'Blut und Ereignisse'; Minion = 'Diener'; Wild = 'Sonstiges' }
$cell = 96; $cols = 6; $colW = 2 * $cell + 26; $rowH = $cell + 34; $left = 20
$povNames = 'dead-crown-flesh', 'heart-of-elder-runes', 'mountain-mother-heart', 'silent-seidr', 'root-seed', 'wandering-hearth'
$rows = 0; foreach ($k in $groups.Keys) { $n = @($defs | Where-Object Tint -eq $k).Count; if ($n) { $rows += [math]::Ceiling($n / $cols) } }
$extra = if ($PovDir) { 34 + $rowH } else { 0 }
$W = $left * 2 + $cols * $colW; $H = 60 + $groups.Count * 34 + $rows * $rowH + $extra + 30
$bmp = New-Object Drawing.Bitmap $W, $H
$g = [Drawing.Graphics]::FromImage($bmp)
$g.Clear([Drawing.Color]::FromArgb(30, 28, 32)); $g.TextRenderingHint = 'AntiAliasGridFit'
$g.InterpolationMode = 'NearestNeighbor'; $g.PixelOffsetMode = 'Half'
$fT = New-Object Drawing.Font 'Segoe UI Semibold', 15; $fH = New-Object Drawing.Font 'Segoe UI Semibold', 12; $fL = New-Object Drawing.Font 'Segoe UI', 8.5
$gold = New-Object Drawing.SolidBrush ([Drawing.Color]::FromArgb(232, 202, 122)); $grey = New-Object Drawing.SolidBrush ([Drawing.Color]::FromArgb(176, 176, 182))
$red = New-Object Drawing.SolidBrush ([Drawing.Color]::FromArgb(220, 90, 90)); $slot = New-Object Drawing.SolidBrush ([Drawing.Color]::FromArgb(44, 42, 48))
$g.DrawString('PoV Unique Jewels: je Juwel Inventarbild (links) und Sockelbild im Baum (rechts); rot = korrumpiert geboren', $fT, $gold, $left, 14)
$y = 54; $missing = 0
function Img($file, $x, $yy) {
  $g.FillRectangle($slot, $x, $yy, $cell, $cell)
  if (Test-Path $file) { $img = [Drawing.Image]::FromFile($file); $g.DrawImage($img, $x, $yy, $cell, $cell); $img.Dispose() } else { $script:missing++ }
}
function Pair($inv, $sock, $label, $x, $yy, $brush) {
  Img $inv $x $yy; Img $sock ($x + $cell + 4) $yy
  $g.DrawString($label, $fL, $brush, (New-Object Drawing.RectangleF $x, ($yy + $cell + 2), ($colW - 6), 30))
}
foreach ($k in $groups.Keys) {
  $list = @($defs | Where-Object Tint -eq $k); if (-not $list.Count) { continue }
  $g.DrawString($groups[$k], $fH, $gold, $left, $y); $y += 28
  for ($i = 0; $i -lt $list.Count; $i++) {
    $d = $list[$i]; $x = $left + ($i % $cols) * $colW; $yy = $y + [math]::Floor($i / $cols) * $rowH
    Pair (Join-Path $forge "sfu-$($d.Key).png") (Join-Path $forge "sfs-$($d.Key).png") $d.Name $x $yy $(if ($d.Corrupt) { $red } else { $grey })
  }
  $y += [math]::Ceiling($list.Count / $cols) * $rowH + 6
}
if ($PovDir) {
  $g.DrawString('Zum Vergleich: PoVs eigene Juwele (Inventar, Sockel)', $fH, $gold, $left, $y); $y += 28
  $i = 0
  foreach ($n in $povNames) {
    Pair (Join-Path $PovDir "inv\PassiveTree.jewel.$n.png") (Join-Path $PovDir "sock\PassiveTree.jewel.socket.$n.png") "PoV: $n" ($left + $i * $colW) $y $grey
    $i++
  }
}
$bmp.Save($Out, [Drawing.Imaging.ImageFormat]::Png); $g.Dispose(); $bmp.Dispose()
"Vorschau: $Out ($($defs.Count) Juwelen, fehlend: $missing)"
