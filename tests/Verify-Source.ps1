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
$sourcePath = Join-Path $repoRoot 'src\CountdownWidget.cs'
$assemblyInfoPath = Join-Path $repoRoot 'src\AssemblyInfo.cs'
$licensePath = Join-Path $repoRoot 'LICENSE'
$readmePath = Join-Path $repoRoot 'README.md'
$screenshotPath = Join-Path $repoRoot 'assets\screenshot.png'
$packageScriptPath = Join-Path $repoRoot 'package.ps1'
$packageReadmePath = Join-Path $repoRoot 'release\README.txt'

Assert-True (Test-Path -LiteralPath $sourcePath -PathType Leaf) 'src/CountdownWidget.cs is missing.'
Assert-True (Test-Path -LiteralPath $assemblyInfoPath -PathType Leaf) 'src/AssemblyInfo.cs is missing.'
Assert-True (Test-Path -LiteralPath $licensePath -PathType Leaf) 'LICENSE is missing.'
Assert-True (Test-Path -LiteralPath $readmePath -PathType Leaf) 'README.md is missing.'
Assert-True (Test-Path -LiteralPath $screenshotPath -PathType Leaf) 'assets/screenshot.png is missing.'
Assert-True (Test-Path -LiteralPath $packageScriptPath -PathType Leaf) 'package.ps1 is missing.'
Assert-True (Test-Path -LiteralPath $packageReadmePath -PathType Leaf) 'release/README.txt is missing.'

$sourceBytes = [System.IO.File]::ReadAllBytes($sourcePath)
$hasUtf8Bom = $sourceBytes.Length -ge 3 -and
    $sourceBytes[0] -eq 0xEF -and
    $sourceBytes[1] -eq 0xBB -and
    $sourceBytes[2] -eq 0xBF
Assert-True $hasUtf8Bom 'src/CountdownWidget.cs must remain UTF-8 with BOM.'

$licenseText = Get-Content -LiteralPath $licensePath -Raw
Assert-True ($licenseText -match 'MIT License') 'LICENSE must contain the MIT License text.'
Assert-True ($licenseText -match 'Copyright \(c\) 2026 George-hcc-design') 'LICENSE must name the owner and year.'

$readmeText = Get-Content -LiteralPath $readmePath -Raw -Encoding UTF8
$chineseTitle = '# ' + [char]0x5012 + [char]0x8BA1 + [char]0x65F6 + [char]0x684C + [char]0x9762 + [char]0x7EC4 + [char]0x4EF6
foreach ($requiredText in @(
    $chineseTitle,
    '# Countdown Widget',
    'v1.0.0',
    'https://github.com/George-hcc-design/CountdownWidget/releases/latest',
    '1903',
    '18:30',
    '45m',
    '90s',
    '2h',
    '%LOCALAPPDATA%\CountdownWidget',
    'build.ps1',
    'package.ps1',
    'MIT',
    'SmartScreen'
)) {
    Assert-True ($readmeText.Contains($requiredText)) "README.md is missing required text: $requiredText"
}

Add-Type -AssemblyName System.Drawing
$screenshot = [System.Drawing.Bitmap]::FromFile($screenshotPath)
try {
    Assert-True ($screenshot.Width -gt 0 -and $screenshot.Height -gt 0) 'Screenshot must be a non-empty PNG image.'
    Assert-True ($screenshot.RawFormat.Guid -eq [System.Drawing.Imaging.ImageFormat]::Png.Guid) 'Screenshot must use PNG format.'
}
finally {
    $screenshot.Dispose()
}

$executables = @(Get-ChildItem -LiteralPath (Join-Path $repoRoot 'src') -Recurse -File -Filter '*.exe')
Assert-True ($executables.Count -eq 0) 'Executable files must not be stored under src/.'

$systemDrivePrefix = 'C' + ':'
$privatePathPattern = [regex]::Escape($systemDrivePrefix) + '\\Users\\[^\\]+'
$driveRootPattern = '(?i)(?<![A-Za-z0-9])[A-Z]:\\'
$localUserPattern = 'Hon' + 'or'
$chatToolPattern = 'Dou' + 'bao'
$secretPattern = '(?i)(password|api[_-]?key|access[_-]?token|secret)\s*[:=]\s*["'']?[A-Za-z0-9_\-]{8,}'
$binaryExtensions = @('.png', '.ico', '.exe', '.zip')
$excludedPrefixes = @('.git/', '.superpowers/', '.worktrees/', 'dist/', '.codex_work/')

$candidateFiles = @(
    git -C $repoRoot ls-files --cached --others --exclude-standard |
        Where-Object {
            $relativePath = $_ -replace '\\', '/'
            $isExcluded = $false
            foreach ($prefix in $excludedPrefixes) {
                if ($relativePath.StartsWith($prefix, [System.StringComparison]::OrdinalIgnoreCase)) {
                    $isExcluded = $true
                    break
                }
            }

            -not $isExcluded -and $binaryExtensions -notcontains [System.IO.Path]::GetExtension($relativePath).ToLowerInvariant()
        }
)

foreach ($relativePath in $candidateFiles) {
    $fullPath = Join-Path $repoRoot $relativePath
    if (-not (Test-Path -LiteralPath $fullPath -PathType Leaf)) {
        continue
    }

    $content = Get-Content -LiteralPath $fullPath -Raw
    Assert-True ($content -notmatch $privatePathPattern) "$relativePath contains an absolute Windows user path."
    Assert-True ($content -notmatch $driveRootPattern) "$relativePath contains an absolute drive-rooted path."
    Assert-True ($content -notmatch $localUserPattern) "$relativePath contains a local username."
    Assert-True ($content -notmatch $chatToolPattern) "$relativePath contains a private chat-tool path marker."
    Assert-True ($content -notmatch $secretPattern) "$relativePath contains a possible credential or secret."
}

Write-Host 'Source boundary verification passed.'
