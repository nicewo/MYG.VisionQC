$ErrorActionPreference = "Stop"
Add-Type -AssemblyName System.Drawing
$target = Join-Path $PSScriptRoot "..\src\MYG.VisionQC.App\Assets\myg-visionqc.ico"
$dir = Split-Path $target -Parent
New-Item -ItemType Directory -Force -Path $dir | Out-Null
$bmp = New-Object System.Drawing.Bitmap 256,256
$g = [System.Drawing.Graphics]::FromImage($bmp)
$g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
$g.Clear([System.Drawing.Color]::Transparent)
$bg = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(255,30,34,42))
$path = New-Object System.Drawing.Drawing2D.GraphicsPath
$path.AddArc(8,8,48,48,180,90); $path.AddArc(200,8,48,48,270,90); $path.AddArc(200,200,48,48,0,90); $path.AddArc(8,200,48,48,90,90); $path.CloseFigure()
$g.FillPath($bg, $path)
$body = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(255,54,65,80))
$pen = New-Object System.Drawing.Pen ([System.Drawing.Color]::FromArgb(255,100,174,235), 7)
$camera = New-Object System.Drawing.Drawing2D.GraphicsPath
$camera.AddArc(48,76,22,22,180,90); $camera.AddArc(186,76,22,22,270,90); $camera.AddArc(186,170,22,22,0,90); $camera.AddArc(48,170,22,22,90,90); $camera.CloseFigure()
$g.FillPath($body, $camera)
$g.DrawPath($pen, $camera)
$g.FillRectangle($body, 91, 59, 74, 25)
$g.FillEllipse((New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(255,15,25,38))), 78, 82, 100, 100)
$g.DrawEllipse((New-Object System.Drawing.Pen ([System.Drawing.Color]::FromArgb(255,91,181,255), 9)), 78, 82, 100, 100)
$g.DrawEllipse((New-Object System.Drawing.Pen ([System.Drawing.Color]::FromArgb(255,149,214,255), 5)), 100, 104, 56, 56)
$g.FillEllipse((New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(255,37,82,123))), 113, 117, 30, 30)
$check = New-Object System.Drawing.Pen ([System.Drawing.Color]::FromArgb(255,247,151,62), 15)
$check.StartCap = [System.Drawing.Drawing2D.LineCap]::Round
$check.EndCap = [System.Drawing.Drawing2D.LineCap]::Round
$g.DrawLines($check, @([System.Drawing.Point]::new(145,178),[System.Drawing.Point]::new(169,201),[System.Drawing.Point]::new(215,146)))
$g.FillEllipse((New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(255,238,65,83))), 177, 88, 13, 13)
$g.Dispose(); $path.Dispose(); $camera.Dispose()
$png = New-Object System.IO.MemoryStream
$bmp.Save($png, [System.Drawing.Imaging.ImageFormat]::Png)
$bytes = $png.ToArray()
$stream = [System.IO.File]::Create($target)
$writer = New-Object System.IO.BinaryWriter($stream)
$writer.Write([UInt16]0); $writer.Write([UInt16]1); $writer.Write([UInt16]1)
$writer.Write([Byte]0); $writer.Write([Byte]0); $writer.Write([Byte]0); $writer.Write([Byte]0)
$writer.Write([UInt16]1); $writer.Write([UInt16]32)
$writer.Write([UInt32]$bytes.Length); $writer.Write([UInt32]22)
$writer.Write($bytes)
$writer.Dispose(); $stream.Dispose(); $png.Dispose(); $bmp.Dispose()
