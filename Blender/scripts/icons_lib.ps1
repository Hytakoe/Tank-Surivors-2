Add-Type -AssemblyName System.Drawing

$script:SvgDir = "h:\UnityProjects\Tank Survivors 2\Blender\Icons_SVG\Upgrades"
$script:PngDir = "h:\UnityProjects\Tank Survivors 2\Tank Survivors 2\Assets\Resources\Icons\Upgrades"
$script:PreviewPath = "h:\UnityProjects\Tank Survivors 2\Blender\Previews\upgrade_icons_preview.png"
New-Item -ItemType Directory -Force -Path $script:SvgDir, $script:PngDir, (Split-Path $script:PreviewPath) | Out-Null

$script:SS = 4
$script:OutSize = 256
$script:CanvasSize = $script:OutSize * $script:SS

function Start-Icon {
    param([string]$Name)
    $script:CurName = $Name
    $script:SvgParts = New-Object System.Collections.Generic.List[string]
    $script:Bmp = New-Object System.Drawing.Bitmap($script:CanvasSize, $script:CanvasSize, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $script:G = [System.Drawing.Graphics]::FromImage($script:Bmp)
    $script:G.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $script:G.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
    $script:G.CompositingQuality = [System.Drawing.Drawing2D.CompositingQuality]::HighQuality
    $script:G.Clear([System.Drawing.Color]::Transparent)
    $script:WhiteBrush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::White)
    $script:ClearBrush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::Transparent)
}

function Add-Poly {
    param([double[]]$Pts, [bool]$Hole = $false)
    $count = [int]($Pts.Length / 2)
    $arr = New-Object 'System.Drawing.PointF[]' $count
    $svgPts = New-Object System.Text.StringBuilder
    for ($i = 0; $i -lt $count; $i++) {
        $x = $Pts[$i * 2]; $y = $Pts[$i * 2 + 1]
        $arr[$i] = New-Object System.Drawing.PointF([float]($x * $script:SS), [float]($y * $script:SS))
        if ($i -gt 0) { [void]$svgPts.Append(' ') }
        [void]$svgPts.Append(([math]::Round($x, 1)).ToString([System.Globalization.CultureInfo]::InvariantCulture))
        [void]$svgPts.Append(',')
        [void]$svgPts.Append(([math]::Round($y, 1)).ToString([System.Globalization.CultureInfo]::InvariantCulture))
    }
    if ($Hole) {
        $prev = $script:G.CompositingMode
        $script:G.CompositingMode = [System.Drawing.Drawing2D.CompositingMode]::SourceCopy
        $script:G.FillPolygon($script:ClearBrush, $arr)
        $script:G.CompositingMode = $prev
        $script:SvgParts.Add("<polygon points=`"$($svgPts.ToString())`" fill=`"#000000`" fill-opacity=`"0`"/>")
    } else {
        $script:G.FillPolygon($script:WhiteBrush, $arr)
        $script:SvgParts.Add("<polygon points=`"$($svgPts.ToString())`" fill=`"#FFFFFF`"/>")
    }
}

function Add-PathStroke {
    param([double[]]$Pts, [double]$Width = 18, [bool]$Closed = $false, [bool]$Hole = $false)
    $count = [int]($Pts.Length / 2)
    $arr = New-Object 'System.Drawing.PointF[]' $count
    $d = New-Object System.Text.StringBuilder
    for ($i = 0; $i -lt $count; $i++) {
        $x = $Pts[$i * 2]; $y = $Pts[$i * 2 + 1]
        $arr[$i] = New-Object System.Drawing.PointF([float]($x * $script:SS), [float]($y * $script:SS))
        $cmd = if ($i -eq 0) { 'M' } else { ' L' }
        [void]$d.Append($cmd)
        [void]$d.Append(([math]::Round($x, 1)).ToString([System.Globalization.CultureInfo]::InvariantCulture))
        [void]$d.Append(',')
        [void]$d.Append(([math]::Round($y, 1)).ToString([System.Globalization.CultureInfo]::InvariantCulture))
    }
    if ($Closed) { [void]$d.Append(' Z') }
    $color = if ($Hole) { [System.Drawing.Color]::Transparent } else { [System.Drawing.Color]::White }
    $pen = New-Object System.Drawing.Pen($color, [float]($Width * $script:SS))
    $pen.StartCap = [System.Drawing.Drawing2D.LineCap]::Flat
    $pen.EndCap = [System.Drawing.Drawing2D.LineCap]::Flat
    $pen.LineJoin = [System.Drawing.Drawing2D.LineJoin]::Miter
    if ($Hole) {
        $prev = $script:G.CompositingMode
        $script:G.CompositingMode = [System.Drawing.Drawing2D.CompositingMode]::SourceCopy
        if ($Closed) { $script:G.DrawPolygon($pen, $arr) } else { $script:G.DrawLines($pen, $arr) }
        $script:G.CompositingMode = $prev
    } else {
        if ($Closed) { $script:G.DrawPolygon($pen, $arr) } else { $script:G.DrawLines($pen, $arr) }
        $sw = ([math]::Round($Width, 1)).ToString([System.Globalization.CultureInfo]::InvariantCulture)
        $script:SvgParts.Add("<path d=`"$($d.ToString())`" fill=`"none`" stroke=`"#FFFFFF`" stroke-width=`"$sw`" stroke-linecap=`"butt`" stroke-linejoin=`"miter`"/>")
    }
    $pen.Dispose()
}

function Add-RingArc {
    param([double]$Cx, [double]$Cy, [double]$R, [double]$StartDeg, [double]$SweepDeg, [double]$Width = 18)
    $pen = New-Object System.Drawing.Pen([System.Drawing.Color]::White, [float]($Width * $script:SS))
    $pen.StartCap = [System.Drawing.Drawing2D.LineCap]::Flat
    $pen.EndCap = [System.Drawing.Drawing2D.LineCap]::Flat
    $d = [float]($R * 2 * $script:SS)
    $x = [float](($Cx - $R) * $script:SS)
    $y = [float](($Cy - $R) * $script:SS)
    $script:G.DrawArc($pen, $x, $y, $d, $d, [float]$StartDeg, [float]$SweepDeg)
    $pen.Dispose()

    # Exact SVG arc path
    $a1 = $StartDeg * [math]::PI / 180.0
    $a2 = ($StartDeg + $SweepDeg) * [math]::PI / 180.0
    $x1 = [math]::Round($Cx + $R * [math]::Cos($a1), 1)
    $y1 = [math]::Round($Cy + $R * [math]::Sin($a1), 1)
    $x2 = [math]::Round($Cx + $R * [math]::Cos($a2), 1)
    $y2 = [math]::Round($Cy + $R * [math]::Sin($a2), 1)
    $large = if ([math]::Abs($SweepDeg) -gt 180) { 1 } else { 0 }
    $sweepFlag = if ($SweepDeg -ge 0) { 1 } else { 0 }
    $inv = [System.Globalization.CultureInfo]::InvariantCulture
    $rf = ([math]::Round($R, 1)).ToString($inv)
    $sw = ([math]::Round($Width, 1)).ToString($inv)
    $script:SvgParts.Add("<path d=`"M$($x1.ToString($inv)),$($y1.ToString($inv)) A$rf,$rf 0 $large,$sweepFlag $($x2.ToString($inv)),$($y2.ToString($inv))`" fill=`"none`" stroke=`"#FFFFFF`" stroke-width=`"$sw`" stroke-linecap=`"butt`"/>")
}

function Add-Circle {
    param([double]$Cx, [double]$Cy, [double]$R, [bool]$Hole = $false)
    $d = [float]($R * 2 * $script:SS)
    $x = [float](($Cx - $R) * $script:SS)
    $y = [float](($Cy - $R) * $script:SS)
    $inv = [System.Globalization.CultureInfo]::InvariantCulture
    if ($Hole) {
        $prev = $script:G.CompositingMode
        $script:G.CompositingMode = [System.Drawing.Drawing2D.CompositingMode]::SourceCopy
        $script:G.FillEllipse($script:ClearBrush, $x, $y, $d, $d)
        $script:G.CompositingMode = $prev
        $script:SvgParts.Add("<circle cx=`"$([math]::Round($Cx,1).ToString($inv))`" cy=`"$([math]::Round($Cy,1).ToString($inv))`" r=`"$([math]::Round($R,1).ToString($inv))`" fill=`"#000000`" fill-opacity=`"0`"/>")
    } else {
        $script:G.FillEllipse($script:WhiteBrush, $x, $y, $d, $d)
        $script:SvgParts.Add("<circle cx=`"$([math]::Round($Cx,1).ToString($inv))`" cy=`"$([math]::Round($Cy,1).ToString($inv))`" r=`"$([math]::Round($R,1).ToString($inv))`" fill=`"#FFFFFF`"/>")
    }
}

function Save-Icon {
    $out = New-Object System.Drawing.Bitmap($script:OutSize, $script:OutSize, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $og = [System.Drawing.Graphics]::FromImage($out)
    $og.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
    $og.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::HighQuality
    $og.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
    $og.CompositingQuality = [System.Drawing.Drawing2D.CompositingQuality]::HighQuality
    $og.Clear([System.Drawing.Color]::Transparent)
    $og.DrawImage($script:Bmp, 0, 0, $script:OutSize, $script:OutSize)
    $og.Dispose()

    $pngPath = Join-Path $script:PngDir ($script:CurName + ".png")
    $out.Save($pngPath, [System.Drawing.Imaging.ImageFormat]::Png)
    $out.Dispose()
    $script:G.Dispose()
    $script:Bmp.Dispose()
    $script:WhiteBrush.Dispose()
    $script:ClearBrush.Dispose()

    # Exact sequential cutout masks matching GDI+ SourceCopy semantics:
    # each hole group masks ALL shapes drawn BEFORE it, leaving shapes drawn AFTER it untouched.
    $defs = New-Object System.Text.StringBuilder
    $accum = New-Object System.Text.StringBuilder
    $maskIdx = 0
    $i = 0
    $n = $script:SvgParts.Count
    while ($i -lt $n) {
        if ($script:SvgParts[$i] -like '*fill-opacity="0"*') {
            $maskIdx++
            [void]$defs.AppendLine("    <mask id=`"m$maskIdx`"><rect width=`"256`" height=`"256`" fill=`"#FFFFFF`"/>")
            while ($i -lt $n -and $script:SvgParts[$i] -like '*fill-opacity="0"*') {
                $hp = $script:SvgParts[$i].Replace('fill="#000000" fill-opacity="0"', 'fill="#000000"')
                [void]$defs.AppendLine("      $hp")
                $i++
            }
            [void]$defs.AppendLine("    </mask>")
            $prev = $accum.ToString()
            [void]$accum.Clear()
            [void]$accum.AppendLine("  <g mask=`"url(#m$maskIdx)`">")
            [void]$accum.Append($prev)
            [void]$accum.AppendLine("  </g>")
        } else {
            [void]$accum.AppendLine("  $($script:SvgParts[$i])")
            $i++
        }
    }
    $defsBlock = if ($defs.Length -gt 0) { "  <defs>`n$($defs.ToString())  </defs>`n" } else { "" }
    $svg = "<svg xmlns=`"http://www.w3.org/2000/svg`" width=`"256`" height=`"256`" viewBox=`"0 0 256 256`">`n$defsBlock$($accum.ToString())</svg>`n"
    $svgPath = Join-Path $script:SvgDir ($script:CurName + ".svg")
    [System.IO.File]::WriteAllText($svgPath, $svg, [System.Text.UTF8Encoding]::new($false))
}
