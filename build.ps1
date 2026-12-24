param([switch]$Test)
$ErrorActionPreference = 'Stop'
Push-Location -LiteralPath $PSScriptRoot
try {
    $framework = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
    $compiler = Join-Path $framework 'csc.exe'
    $wpf = Join-Path $framework 'WPF'
    New-Item -ItemType Directory -Path 'build' -Force | Out-Null
    Add-Type -AssemblyName System.Drawing

    # The stacked deck mark in the sidebar, rendered at several Explorer icon sizes.
    $images = @()
    foreach ($size in 16, 24, 32, 48, 64, 128, 256) {
        $bitmap = [System.Drawing.Bitmap]::new($size, $size)
        $canvas = [System.Drawing.Graphics]::FromImage($bitmap)
        $canvas.SmoothingMode = 'AntiAlias'
        $canvas.ScaleTransform($size/44.0, $size/44.0)
        $ink = [System.Drawing.SolidBrush]::new([System.Drawing.ColorTranslator]::FromHtml('#132139'))
        $canvas.FillEllipse($ink, 0, 0, 44, 44)
        foreach ($level in 2,1,0) {
            $y = 7 + $level * 7
            [System.Drawing.PointF[]]$points = @(
                [System.Drawing.PointF]::new(7, $y+7)
                [System.Drawing.PointF]::new(22, $y)
                [System.Drawing.PointF]::new(37, $y+7)
                [System.Drawing.PointF]::new(22, $y+14)
            )
            $color = @('#8CF2D9','#43D6B7','#27AB9D')[$level]
            $fill = [System.Drawing.SolidBrush]::new([System.Drawing.ColorTranslator]::FromHtml($color))
            $pen = [System.Drawing.Pen]::new($ink, 1.8)
            $canvas.FillPolygon($fill, $points)
            $canvas.DrawPolygon($pen, $points)
            $pen.Dispose()
            $fill.Dispose()
        }
        $memory = [System.IO.MemoryStream]::new()
        $bitmap.Save($memory, [System.Drawing.Imaging.ImageFormat]::Png)
        $images += [pscustomobject]@{ Size = $size % 256; Bytes = $memory.ToArray() }
        $memory.Dispose()
        $ink.Dispose()
        $canvas.Dispose()
        $bitmap.Dispose()
    }
    $writer = [System.IO.BinaryWriter]::new([System.IO.File]::Create((Join-Path $PSScriptRoot 'build\PocketDeck.ico')))
    try {
        $writer.Write([UInt16]0)
        $writer.Write([UInt16]1)
        $writer.Write([UInt16]$images.Count)
        $offset = 6 + 16*$images.Count
        foreach ($image in $images) {
            $writer.Write([byte]$image.Size)
            $writer.Write([byte]$image.Size)
            $writer.Write([UInt16]0)
            $writer.Write([UInt16]1)
            $writer.Write([UInt16]32)
            $writer.Write([int]$image.Bytes.Length)
            $writer.Write([int]$offset)
            $offset += $image.Bytes.Length
        }
        foreach ($image in $images) { $writer.Write([byte[]]$image.Bytes) }
    } finally { $writer.Dispose() }

    $refs = @("System.Xaml", "System.Windows.Forms", "System.IO.Compression", "System.IO.Compression.FileSystem") |
        ForEach-Object { "/reference:$framework\$_.dll" }
    $refs += @("PresentationCore", "PresentationFramework", "WindowsBase") |
        ForEach-Object { "/reference:$wpf\$_.dll" }
    & $compiler /nologo /codepage:65001 /optimize+ /platform:x64 /target:winexe /out:build\PocketDeck.exe /win32icon:build\PocketDeck.ico /win32manifest:src\app.manifest /resource:src\Main.xaml,Main.xaml /resource:src\Row.xaml,Row.xaml @refs src\*.cs
    if ($LASTEXITCODE) { throw "Build failed" }
    if ($Test) {
        & $compiler /nologo /codepage:65001 /platform:x64 /out:build\Check.exe src\Android.cs src\Batch.cs src\Commands.cs src\Sample.cs tests\Check.cs
        if ($LASTEXITCODE) { throw 'Test compilation failed' }
        & .\build\Check.exe
        if ($LASTEXITCODE) { throw 'Tests failed' }
        $preview = Start-Process -FilePath '.\build\PocketDeck.exe' -ArgumentList '--preview','build\screens' -WindowStyle Hidden -PassThru -Wait
        if ($preview.ExitCode) { throw 'UI preview failed' }
        foreach ($page in 'devices','running','second','third','result','activity','setup') {
            if (!(Test-Path -LiteralPath "build\screens\$page.png")) { throw "Missing $page preview" }
        }
        Write-Output 'Rendered seven sample views.'
    }
} finally { Pop-Location }
