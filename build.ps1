param(
    [string]$OutputDirectory = (Join-Path $PSScriptRoot 'dist'),
    [string]$CompilerPath
)

$ErrorActionPreference = 'Stop'

$windowsDirectory = [Environment]::GetFolderPath([Environment+SpecialFolder]::Windows)

if ([string]::IsNullOrWhiteSpace($CompilerPath)) {
    $compilerCandidates = @(
        (Join-Path $windowsDirectory 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'),
        (Join-Path $windowsDirectory 'Microsoft.NET\Framework\v4.0.30319\csc.exe')
    )
    $CompilerPath = $compilerCandidates | Where-Object { Test-Path -LiteralPath $_ -PathType Leaf } | Select-Object -First 1
}

if ([string]::IsNullOrWhiteSpace($CompilerPath) -or -not (Test-Path -LiteralPath $CompilerPath -PathType Leaf)) {
    throw "C# compiler not found. Install or enable .NET Framework 4.8, or pass -CompilerPath with a valid csc.exe path. Requested path: $CompilerPath"
}

$sourcePath = Join-Path $PSScriptRoot 'src\CountdownWidget.cs'
$assemblyInfoPath = Join-Path $PSScriptRoot 'src\AssemblyInfo.cs'
$iconPath = Join-Path $PSScriptRoot 'assets\countdown.ico'

foreach ($requiredPath in @($sourcePath, $assemblyInfoPath, $iconPath)) {
    if (-not (Test-Path -LiteralPath $requiredPath -PathType Leaf)) {
        throw "Required build input not found: $requiredPath"
    }
}

$outputFullPath = [System.IO.Path]::GetFullPath($OutputDirectory)
New-Item -ItemType Directory -Path $outputFullPath -Force | Out-Null
$outputExe = Join-Path $outputFullPath 'CountdownWidget.exe'

if (Test-Path -LiteralPath $outputExe) {
    Remove-Item -LiteralPath $outputExe -Force
}

$compilerArguments = @(
    '/nologo',
    '/target:winexe',
    '/optimize+',
    '/platform:anycpu',
    "/win32icon:$iconPath",
    "/out:$outputExe",
    '/reference:System.dll',
    '/reference:System.Drawing.dll',
    '/reference:System.Windows.Forms.dll',
    $sourcePath,
    $assemblyInfoPath
)

Write-Host "Building CountdownWidget with $CompilerPath"
& $CompilerPath @compilerArguments

if ($LASTEXITCODE -ne 0 -or -not (Test-Path -LiteralPath $outputExe -PathType Leaf)) {
    throw "C# compilation failed with exit code $LASTEXITCODE."
}

Write-Host "Built $outputExe"
