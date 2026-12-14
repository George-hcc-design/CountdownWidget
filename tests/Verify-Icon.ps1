$ErrorActionPreference = 'Stop'

function Assert-True {
    param(
        [bool]$Condition,
        [string]$Message
    )

    if (-not $Condition) {
        throw "Verification failed: $Message"
    }
}

$repoRoot = Split-Path -Parent $PSScriptRoot
$pngPath = Join-Path $repoRoot 'assets\countdown-icon.png'
$icoPath = Join-Path $repoRoot 'assets\countdown.ico'

Assert-True (Test-Path -LiteralPath $pngPath -PathType Leaf) 'assets/countdown-icon.png is missing.'
Assert-True (Test-Path -LiteralPath $icoPath -PathType Leaf) 'assets/countdown.ico is missing.'

Add-Type -AssemblyName System.Drawing
$bitmap = [System.Drawing.Bitmap]::FromFile($pngPath)
try {
    Assert-True ($bitmap.Width -eq 1024 -and $bitmap.Height -eq 1024) 'PNG must be exactly 1024x1024.'
    Assert-True (($bitmap.PixelFormat -band [System.Drawing.Imaging.PixelFormat]::Alpha) -ne 0) 'PNG must have an alpha channel.'

    $corners = @(
        $bitmap.GetPixel(0, 0),
        $bitmap.GetPixel($bitmap.Width - 1, 0),
        $bitmap.GetPixel(0, $bitmap.Height - 1),
        $bitmap.GetPixel($bitmap.Width - 1, $bitmap.Height - 1)
    )
    Assert-True (($corners | Where-Object { $_.A -lt 16 }).Count -eq 4) 'PNG corners must be transparent.'
    Assert-True ($bitmap.GetPixel(512, 512).A -gt 240) 'PNG center must contain an opaque icon.'
}
finally {
    $bitmap.Dispose()
}

$stream = [System.IO.File]::OpenRead($icoPath)
$reader = New-Object System.IO.BinaryReader($stream)
try {
    Assert-True ($reader.ReadUInt16() -eq 0) 'ICO reserved header must be zero.'
    Assert-True ($reader.ReadUInt16() -eq 1) 'ICO type must be icon.'
    $count = $reader.ReadUInt16()
    Assert-True ($count -eq 7) 'ICO must contain exactly seven frames.'

    $actualSizes = @()
    for ($index = 0; $index -lt $count; $index++) {
        $widthByte = $reader.ReadByte()
        $heightByte = $reader.ReadByte()
        $width = if ($widthByte -eq 0) { 256 } else { [int]$widthByte }
        $height = if ($heightByte -eq 0) { 256 } else { [int]$heightByte }
        $reader.ReadByte() | Out-Null
        $reader.ReadByte() | Out-Null
        $reader.ReadUInt16() | Out-Null
        $reader.ReadUInt16() | Out-Null
        $bytesInResource = $reader.ReadUInt32()
        $imageOffset = $reader.ReadUInt32()

        Assert-True ($width -eq $height) "ICO frame $index must be square."
        Assert-True ($bytesInResource -gt 0) "ICO frame $index must contain image data."
        Assert-True (($imageOffset + $bytesInResource) -le $stream.Length) "ICO frame $index points outside the file."
        $actualSizes += $width
    }

    $expectedSizes = @(16, 24, 32, 48, 64, 128, 256)
    $actualSizes = @($actualSizes | Sort-Object)
    Assert-True (($actualSizes -join ',') -eq ($expectedSizes -join ',')) 'ICO frame sizes must be 16,24,32,48,64,128,256.'
}
finally {
    $reader.Dispose()
    $stream.Dispose()
}

Write-Host 'Icon asset verification passed.'
