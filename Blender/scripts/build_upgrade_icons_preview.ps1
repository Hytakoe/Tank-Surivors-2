Add-Type -AssemblyName System.Drawing

$pngDir = "h:\UnityProjects\Tank Survivors 2\Tank Survivors 2\Assets\Resources\Icons\Upgrades"
$outPath = "h:\UnityProjects\Tank Survivors 2\Blender\Previews\upgrade_icons_preview.png"
New-Item -ItemType Directory -Force -Path (Split-Path $outPath) | Out-Null

$files = Get-ChildItem -Path $pngDir -Filter *.png | Sort-Object Name
$cols = 5
$rows = [int][math]::Ceiling($files.Count / $cols)
$cellW = 240
$cellH = 260
$pad = 24
$headerH = 64

$W = $pad + $cols * ($cellW + $pad)
$H = $headerH + $pad + $rows * ($cellH + $pad)

$sheet = New-Object System.Drawing.Bitmap($W, $H, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
$g = [System.Drawing.Graphics]::FromImage($sheet)
$g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
$g.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
$g.TextRenderingHint = [System.Drawing.Text.TextRenderingHint]::AntiAliasGridFit

# Dark background matching game UI theme (#0F172A)
$bg = [System.Drawing.Color]::FromArgb(255, 15, 23, 42)
$cardBg = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(255, 30, 40, 54))
$cardBorder = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(255, 59, 77, 102), 2)
$guidePen = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(35, 14, 165, 233), 1)
$titleBrush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(255, 248, 250, 252))
$subBrush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(255, 148, 163, 184))
$titleFont = New-Object System.Drawing.Font("Segoe UI", 20, [System.Drawing.FontStyle]::Bold)
$labelFont = New-Object System.Drawing.Font("Consolas", 13, [System.Drawing.FontStyle]::Bold)
$sf = New-Object System.Drawing.StringFormat
$sf.Alignment = [System.Drawing.StringAlignment]::Center
$sf.LineAlignment = [System.Drawing.StringAlignment]::Center

$g.Clear($bg)
$g.DrawString("Tank Survivors 2 — Upgrade Icons Preview ($($files.Count) icons, 256x256 RGBA)", $titleFont, $titleBrush, [float]$pad, [float]18)

for ($i = 0; $i -lt $files.Count; $i++) {
    $col = $i % $cols
    $row = [int][math]::Floor($i / $cols)
    $x = $pad + $col * ($cellW + $pad)
    $y = $headerH + $pad + $row * ($cellH + $pad)

    $g.FillRectangle($cardBg, $x, $y, $cellW, $cellH)
    $g.DrawRectangle($cardBorder, $x, $y, $cellW, $cellH)

    # Preview box (180x180) with subtle 15% safe-margin box
    $boxSize = 180
    $bx = $x + [int](($cellW - $boxSize) / 2)
    $by = $y + 18
    $g.DrawRectangle($guidePen, $bx, $by, $boxSize, $boxSize)

    $icon = [System.Drawing.Image]::FromFile($files[$i].FullName)
    $g.DrawImage($icon, $bx, $by, $boxSize, $boxSize)
    $icon.Dispose()

    $name = [System.IO.Path]::GetFileNameWithoutExtension($files[$i].Name)
    $rectF = New-Object System.Drawing.RectangleF([float]$x, [float]($y + 206), [float]$cellW, [float]42)
    $g.DrawString($name, $labelFont, $subBrush, $rectF, $sf)
}

$sheet.Save($outPath, [System.Drawing.Imaging.ImageFormat]::Png)
$g.Dispose(); $sheet.Dispose()
$cardBg.Dispose(); $cardBorder.Dispose(); $guidePen.Dispose()
$titleBrush.Dispose(); $subBrush.Dispose(); $titleFont.Dispose(); $labelFont.Dispose(); $sf.Dispose()
Write-Output "Saved contact sheet: $outPath ($W x $H)"
