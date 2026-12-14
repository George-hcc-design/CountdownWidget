param(
    [switch]$VerifyPackage
)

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

function Invoke-BuildScript {
    param(
        [string]$ScriptPath,
        [string]$OutputDirectory
    )

    & $ScriptPath -OutputDirectory $OutputDirectory
    if ($LASTEXITCODE -ne 0) {
        throw "Build script failed with exit code $LASTEXITCODE."
    }
}

Add-Type @'
using System;
using System.Runtime.InteropServices;

public static class CountdownWidgetWindowProbe
{
    private delegate bool EnumWindowsProc(IntPtr windowHandle, IntPtr state);

    [DllImport("user32.dll")]
    private static extern bool EnumWindows(EnumWindowsProc callback, IntPtr state);

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr windowHandle, out uint processId);

    [DllImport("user32.dll")]
    private static extern bool IsWindowVisible(IntPtr windowHandle);

    public static IntPtr FindVisibleTopLevelWindow(int processId)
    {
        IntPtr result = IntPtr.Zero;
        EnumWindows(delegate(IntPtr windowHandle, IntPtr state)
        {
            uint ownerProcessId;
            GetWindowThreadProcessId(windowHandle, out ownerProcessId);
            if (ownerProcessId == processId && IsWindowVisible(windowHandle))
            {
                result = windowHandle;
                return false;
            }
            return true;
        }, IntPtr.Zero);
        return result;
    }
}
'@

$repoRoot = Split-Path -Parent $PSScriptRoot
$buildScript = Join-Path $repoRoot 'build.ps1'
$packageScript = Join-Path $repoRoot 'package.ps1'
$distPath = Join-Path $repoRoot 'dist'
$exePath = Join-Path $distPath 'CountdownWidget.exe'

Assert-True (Test-Path -LiteralPath $buildScript -PathType Leaf) 'build.ps1 is missing.'

if ($VerifyPackage) {
    Assert-True (Test-Path -LiteralPath $packageScript -PathType Leaf) 'package.ps1 is missing.'
}

if (-not $VerifyPackage -and (Test-Path -LiteralPath $distPath)) {
    $resolvedDist = [System.IO.Path]::GetFullPath($distPath)
    $resolvedRepo = [System.IO.Path]::GetFullPath($repoRoot).TrimEnd('\') + '\'
    Assert-True ($resolvedDist.StartsWith($resolvedRepo, [System.StringComparison]::OrdinalIgnoreCase)) 'Refusing to clear a dist directory outside the repository.'
    Remove-Item -LiteralPath $resolvedDist -Recurse -Force
}

if ($VerifyPackage) {
    & $packageScript -OutputDirectory $distPath
    if ($LASTEXITCODE -ne 0) {
        throw "Package script failed with exit code $LASTEXITCODE."
    }
}
else {
    Invoke-BuildScript -ScriptPath $buildScript -OutputDirectory $distPath
}
Assert-True (Test-Path -LiteralPath $exePath -PathType Leaf) 'dist/CountdownWidget.exe was not created.'

$versionInfo = [System.Diagnostics.FileVersionInfo]::GetVersionInfo($exePath)
Assert-True ($versionInfo.ProductName -eq 'CountdownWidget') 'ProductName must be CountdownWidget.'
Assert-True ($versionInfo.FileDescription -eq 'CountdownWidget') 'FileDescription must be CountdownWidget.'
Assert-True ($versionInfo.CompanyName -eq 'George-hcc-design') 'CompanyName must be George-hcc-design.'
Assert-True ($versionInfo.FileVersion -eq '1.0.0.0') 'FileVersion must be 1.0.0.0.'

$assemblyName = [System.Reflection.AssemblyName]::GetAssemblyName($exePath)
Assert-True ($assemblyName.Version.ToString() -eq '1.0.0.0') 'Assembly version must be 1.0.0.0.'
Assert-True ($assemblyName.ProcessorArchitecture -eq [System.Reflection.ProcessorArchitecture]::MSIL) 'Assembly must target AnyCPU/MSIL.'

Add-Type -AssemblyName System.Drawing
$icon = [System.Drawing.Icon]::ExtractAssociatedIcon($exePath)
try {
    Assert-True ($null -ne $icon) 'An application icon must be embedded in the executable.'
    Assert-True ($icon.Width -gt 0 -and $icon.Height -gt 0) 'The embedded application icon must be readable.'
}
finally {
    if ($null -ne $icon) {
        $icon.Dispose()
    }
}

$process = Start-Process -FilePath $exePath -PassThru
try {
    $deadline = [DateTime]::UtcNow.AddSeconds(12)
    $mainWindowHandle = [IntPtr]::Zero
    do {
        Start-Sleep -Milliseconds 200
        $process.Refresh()
        if (-not $process.HasExited) {
            $mainWindowHandle = [CountdownWidgetWindowProbe]::FindVisibleTopLevelWindow($process.Id)
        }
    } while (-not $process.HasExited -and $mainWindowHandle -eq [IntPtr]::Zero -and [DateTime]::UtcNow -lt $deadline)

    Assert-True (-not $process.HasExited) 'Application exited before opening its window.'
    Assert-True ($mainWindowHandle -ne [IntPtr]::Zero) 'Application main window did not appear.'
}
finally {
    if (-not $process.HasExited) {
        $process.Kill()
        $process.WaitForExit()
    }
    $process.Dispose()
}

$tempBase = [System.IO.Path]::GetFullPath([System.IO.Path]::GetTempPath()).TrimEnd('\') + '\'
$tempRoot = Join-Path $tempBase ('Countdown Widget Build Test-' + [Guid]::NewGuid().ToString('N'))
$resolvedTempRoot = [System.IO.Path]::GetFullPath($tempRoot)
Assert-True ($resolvedTempRoot.StartsWith($tempBase, [System.StringComparison]::OrdinalIgnoreCase)) 'Temporary build path must stay under the system temp directory.'

try {
    New-Item -ItemType Directory -Path $resolvedTempRoot | Out-Null
    Copy-Item -LiteralPath $buildScript -Destination (Join-Path $resolvedTempRoot 'build.ps1')
    Copy-Item -LiteralPath (Join-Path $repoRoot 'src') -Destination (Join-Path $resolvedTempRoot 'src') -Recurse
    Copy-Item -LiteralPath (Join-Path $repoRoot 'assets') -Destination (Join-Path $resolvedTempRoot 'assets') -Recurse

    $spacedOutput = Join-Path $resolvedTempRoot 'build output'
    Invoke-BuildScript -ScriptPath (Join-Path $resolvedTempRoot 'build.ps1') -OutputDirectory $spacedOutput
    Assert-True (Test-Path -LiteralPath (Join-Path $spacedOutput 'CountdownWidget.exe') -PathType Leaf) 'Build failed when the repository path contained spaces.'
}
finally {
    if (Test-Path -LiteralPath $resolvedTempRoot) {
        Remove-Item -LiteralPath $resolvedTempRoot -Recurse -Force
    }
}

if ($VerifyPackage) {
    $zipName = 'CountdownWidget-v1.0.0-windows.zip'
    $zipPath = Join-Path $distPath $zipName
    $checksumsPath = Join-Path $distPath 'SHA256SUMS.txt'

    Assert-True (Test-Path -LiteralPath $zipPath -PathType Leaf) "$zipName is missing."
    Assert-True (Test-Path -LiteralPath $checksumsPath -PathType Leaf) 'SHA256SUMS.txt is missing.'

    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $archive = [System.IO.Compression.ZipFile]::OpenRead($zipPath)
    try {
        $entryNames = @($archive.Entries | ForEach-Object { $_.FullName } | Sort-Object)
        $expectedEntries = @('CountdownWidget.exe', 'LICENSE', 'README.txt') | Sort-Object
        Assert-True (($entryNames -join ',') -eq ($expectedEntries -join ',')) 'Release ZIP must contain exactly CountdownWidget.exe, LICENSE, and README.txt.'
        foreach ($entry in $archive.Entries) {
            Assert-True ($entry.Length -gt 0) "Release ZIP entry is empty: $($entry.FullName)"
        }
    }
    finally {
        $archive.Dispose()
    }

    $checksumText = (Get-Content -LiteralPath $checksumsPath -Raw).Trim()
    $checksumPattern = '^([A-Fa-f0-9]{64})\s+\*?CountdownWidget-v1\.0\.0-windows\.zip$'
    Assert-True ($checksumText -match $checksumPattern) 'SHA256SUMS.txt must contain one SHA-256 line for the release ZIP.'
    $actualHash = (Get-FileHash -LiteralPath $zipPath -Algorithm SHA256).Hash
    Assert-True ($Matches[1].ToUpperInvariant() -eq $actualHash.ToUpperInvariant()) 'Release ZIP hash does not match SHA256SUMS.txt.'

    $packageTempBase = [System.IO.Path]::GetFullPath([System.IO.Path]::GetTempPath()).TrimEnd('\') + '\'
    $packageTempRoot = Join-Path $packageTempBase ('CountdownWidget Package Test-' + [Guid]::NewGuid().ToString('N'))
    $resolvedPackageTempRoot = [System.IO.Path]::GetFullPath($packageTempRoot)
    Assert-True ($resolvedPackageTempRoot.StartsWith($packageTempBase, [System.StringComparison]::OrdinalIgnoreCase)) 'Package verification path must stay under the system temp directory.'

    try {
        Expand-Archive -LiteralPath $zipPath -DestinationPath $resolvedPackageTempRoot
        $packagedExe = Join-Path $resolvedPackageTempRoot 'CountdownWidget.exe'
        $packagedReadme = Join-Path $resolvedPackageTempRoot 'README.txt'
        $packagedLicense = Join-Path $resolvedPackageTempRoot 'LICENSE'

        Assert-True (Test-Path -LiteralPath $packagedExe -PathType Leaf) 'Packaged executable is missing after extraction.'
        Assert-True (Test-Path -LiteralPath $packagedReadme -PathType Leaf) 'Packaged README.txt is missing after extraction.'
        Assert-True (Test-Path -LiteralPath $packagedLicense -PathType Leaf) 'Packaged LICENSE is missing after extraction.'

        $releaseExeHash = (Get-FileHash -LiteralPath $exePath -Algorithm SHA256).Hash
        $packagedExeHash = (Get-FileHash -LiteralPath $packagedExe -Algorithm SHA256).Hash
        Assert-True ($packagedExeHash -eq $releaseExeHash) 'Packaged executable must be byte-identical to the final release executable.'

        $packagedVersion = [System.Diagnostics.FileVersionInfo]::GetVersionInfo($packagedExe)
        Assert-True ($packagedVersion.ProductName -eq 'CountdownWidget') 'Packaged ProductName must be CountdownWidget.'
        Assert-True ($packagedVersion.FileDescription -eq 'CountdownWidget') 'Packaged FileDescription must be CountdownWidget.'
        Assert-True ($packagedVersion.CompanyName -eq 'George-hcc-design') 'Packaged CompanyName must be George-hcc-design.'
        Assert-True ($packagedVersion.FileVersion -eq '1.0.0.0') 'Packaged FileVersion must be 1.0.0.0.'

        $packageReadmeText = Get-Content -LiteralPath $packagedReadme -Raw -Encoding UTF8
        foreach ($requiredPackageText in @('CountdownWidget.exe', '45m', 'SmartScreen', 'MIT License')) {
            Assert-True ($packageReadmeText.Contains($requiredPackageText)) "Packaged README.txt is missing required text: $requiredPackageText"
        }

        $packageLicenseText = Get-Content -LiteralPath $packagedLicense -Raw
        Assert-True ($packageLicenseText -match 'MIT License') 'Packaged LICENSE must contain the MIT License.'

        $driveRootPattern = '(?i)(?<![A-Za-z0-9])[A-Z]:\\'
        $localUserPattern = 'Hon' + 'or'
        $chatToolPattern = 'Dou' + 'bao'
        $secretPattern = '(?i)(password|api[_-]?key|access[_-]?token|secret)\s*[:=]\s*["'']?[A-Za-z0-9_\-]{8,}'
        foreach ($packageFile in Get-ChildItem -LiteralPath $resolvedPackageTempRoot -Recurse -File) {
            $packageBytes = [System.IO.File]::ReadAllBytes($packageFile.FullName)
            $packageStrings = [System.Text.Encoding]::ASCII.GetString($packageBytes) + "`n" + [System.Text.Encoding]::Unicode.GetString($packageBytes)
            Assert-True ($packageStrings -notmatch $driveRootPattern) "Release ZIP contains an absolute drive-rooted path in $($packageFile.Name)."
            Assert-True ($packageStrings -notmatch $localUserPattern) "Release ZIP contains a local username in $($packageFile.Name)."
            Assert-True ($packageStrings -notmatch $chatToolPattern) "Release ZIP contains a private chat-tool marker in $($packageFile.Name)."
            Assert-True ($packageStrings -notmatch $secretPattern) "Release ZIP contains a possible credential or secret in $($packageFile.Name)."
        }
    }
    finally {
        if (Test-Path -LiteralPath $resolvedPackageTempRoot) {
            Remove-Item -LiteralPath $resolvedPackageTempRoot -Recurse -Force
        }
    }

    Write-Host 'Build and release package verification passed.'
}
else {
    Write-Host 'Build verification passed: clean build, metadata, icon, launch, and spaced-path build.'
}
