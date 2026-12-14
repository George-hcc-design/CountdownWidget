param(
    [string]$OutputDirectory = (Join-Path $PSScriptRoot 'dist'),
    [string]$CompilerPath
)

$ErrorActionPreference = 'Stop'

$buildScript = Join-Path $PSScriptRoot 'build.ps1'
$licensePath = Join-Path $PSScriptRoot 'LICENSE'
$readmePath = Join-Path $PSScriptRoot 'release\README.txt'
$zipName = 'CountdownWidget-v1.0.0-windows.zip'
$knownOutputNames = @('CountdownWidget.exe', 'README.txt', $zipName, 'SHA256SUMS.txt')

foreach ($requiredPath in @($buildScript, $licensePath, $readmePath)) {
    if (-not (Test-Path -LiteralPath $requiredPath -PathType Leaf)) {
        throw "Required package input not found: $requiredPath"
    }
}

$outputFullPath = [System.IO.Path]::GetFullPath($OutputDirectory)
New-Item -ItemType Directory -Path $outputFullPath -Force | Out-Null

foreach ($outputName in $knownOutputNames) {
    $knownOutputPath = Join-Path $outputFullPath $outputName
    if (Test-Path -LiteralPath $knownOutputPath) {
        Remove-Item -LiteralPath $knownOutputPath -Force
    }
}

$tempBase = [System.IO.Path]::GetFullPath([System.IO.Path]::GetTempPath()).TrimEnd('\') + '\'
$tempRoot = Join-Path $tempBase ('CountdownWidget Package-' + [Guid]::NewGuid().ToString('N'))
$resolvedTempRoot = [System.IO.Path]::GetFullPath($tempRoot)
if (-not $resolvedTempRoot.StartsWith($tempBase, [System.StringComparison]::OrdinalIgnoreCase)) {
    throw 'Temporary package path must stay under the system temp directory.'
}

try {
    $buildOutput = Join-Path $resolvedTempRoot 'build'
    $packageRoot = Join-Path $resolvedTempRoot 'package'
    New-Item -ItemType Directory -Path $buildOutput, $packageRoot -Force | Out-Null

    if ([string]::IsNullOrWhiteSpace($CompilerPath)) {
        & $buildScript -OutputDirectory $buildOutput
    }
    else {
        & $buildScript -OutputDirectory $buildOutput -CompilerPath $CompilerPath
    }

    $builtExe = Join-Path $buildOutput 'CountdownWidget.exe'
    if ($LASTEXITCODE -ne 0 -or -not (Test-Path -LiteralPath $builtExe -PathType Leaf)) {
        throw "Release build failed with exit code $LASTEXITCODE."
    }

    $packageExe = Join-Path $packageRoot 'CountdownWidget.exe'
    Copy-Item -LiteralPath $builtExe -Destination $packageExe
    Copy-Item -LiteralPath $licensePath -Destination (Join-Path $packageRoot 'LICENSE')
    Copy-Item -LiteralPath $readmePath -Destination (Join-Path $packageRoot 'README.txt')

    Copy-Item -LiteralPath $packageExe -Destination (Join-Path $outputFullPath 'CountdownWidget.exe')
    Copy-Item -LiteralPath $readmePath -Destination (Join-Path $outputFullPath 'README.txt')

    $zipPath = Join-Path $outputFullPath $zipName
    Compress-Archive -Path (Join-Path $packageRoot '*') -DestinationPath $zipPath -CompressionLevel Optimal

    $zipHash = (Get-FileHash -LiteralPath $zipPath -Algorithm SHA256).Hash
    $checksumPath = Join-Path $outputFullPath 'SHA256SUMS.txt'
    [System.IO.File]::WriteAllText($checksumPath, "$zipHash  $zipName`r`n", [System.Text.Encoding]::ASCII)

    Write-Host "Packaged $zipPath"
    Write-Host "SHA-256 $zipHash"
}
finally {
    if (Test-Path -LiteralPath $resolvedTempRoot) {
        Remove-Item -LiteralPath $resolvedTempRoot -Recurse -Force
    }
}
