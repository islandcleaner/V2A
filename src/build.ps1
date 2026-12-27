param([switch]$Test)
$ErrorActionPreference='Stop'
Push-Location (Split-Path $PSScriptRoot)
try {
    Add-Type -AssemblyName System.Drawing
    $bitmap=[System.Drawing.Bitmap]::new(64,64)
    $g=[System.Drawing.Graphics]::FromImage($bitmap)
    $g.SmoothingMode='AntiAlias'
    $shape=[System.Drawing.Drawing2D.GraphicsPath]::new()
    $shape.AddArc(1,1,30,30,180,90)
    $shape.AddArc(33,1,30,30,270,90)
    $shape.AddArc(33,33,30,30,0,90)
    $shape.AddArc(1,33,30,30,90,90)
    $shape.CloseFigure()
    $brush=[System.Drawing.Drawing2D.LinearGradientBrush]::new([System.Drawing.Point]::new(0,0),[System.Drawing.Point]::new(12,64),[System.Drawing.Color]::FromArgb(53,176,255),[System.Drawing.Color]::FromArgb(14,80,234))
    $g.FillPath($brush,$shape)
    $pen=[System.Drawing.Pen]::new([System.Drawing.Color]::White,5)
    $pen.StartCap='Round'
    $pen.EndCap='Round'
    $x=12
    foreach($h in 4,11,19,9,14,5) {
        $g.DrawLine($pen,$x,(32-$h),$x,(32+$h))
        $x+=8
    }
    $icon=[System.Drawing.Icon]::FromHandle($bitmap.GetHicon())
    $stream=[System.IO.File]::Create("$PWD\src\V2A.ico")
    $icon.Save($stream)
    $stream.Close()
    $icon.Dispose()
    $g.Dispose()
    $bitmap.Dispose()
    $options=@('/out:V2A.exe','/target:winexe')
    if ($Test) { $options=@('/out:V2A.Tests.exe','/target:exe','/define:TEST','src\Tests.cs') }
    & "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /optimize+ /platform:x64 /win32icon:src\V2A.ico /win32manifest:src\app.manifest /resource:src\index.html,index.html /r:System.Web.Extensions.dll /r:bin\Microsoft.Web.WebView2.Core.dll /r:bin\Microsoft.Web.WebView2.WinForms.dll @options src\App.cs src\Media.cs
    if($LASTEXITCODE) { throw 'Compilation failed' }
} finally { Pop-Location }
