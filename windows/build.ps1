$ErrorActionPreference = "Stop"

$scriptDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$repoRoot = Split-Path -Parent $scriptDir
$distDir = Join-Path $repoRoot "dist"
if (!(Test-Path $distDir)) { New-Item -ItemType Directory -Path $distDir | Out-Null }

$frameworkDir = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319"
$csc = Join-Path $frameworkDir "csc.exe"
$wpfDir = Join-Path $frameworkDir "WPF"

if (!(Test-Path $csc)) {
    throw "Cannot find .NET Framework C# compiler at $csc"
}

$outGuiExe = Join-Path $distDir "ZeroBox.exe"
$outTestExe = Join-Path $distDir "ZeroBox_SelfTest.exe"

$sources = @(
    (Join-Path $scriptDir "Models\SandboxPolicy.cs"),
    (Join-Path $scriptDir "Models\SandboxSession.cs"),
    (Join-Path $scriptDir "Core\Win32Native.cs"),
    (Join-Path $scriptDir "Core\AppContainerEngine.cs"),
    (Join-Path $scriptDir "Core\WindowsSandboxEngine.cs"),
    (Join-Path $scriptDir "Core\SandboxieEngine.cs"),
    (Join-Path $scriptDir "Core\BrowserSandboxEngine.cs"),
    (Join-Path $scriptDir "Core\CryptoVaultEngine.cs"),
    (Join-Path $scriptDir "Core\SandboxOrchestrator.cs"),
    (Join-Path $scriptDir "UI\UiTheme.cs"),
    (Join-Path $scriptDir "UI\MainWindow.cs"),
    (Join-Path $scriptDir "Program.cs")
)

$refs = @(
    "/r:$wpfDir\PresentationFramework.dll",
    "/r:$wpfDir\PresentationCore.dll",
    "/r:$wpfDir\WindowsBase.dll",
    "/r:$frameworkDir\System.Xaml.dll",
    "/r:$frameworkDir\System.Runtime.Serialization.dll",
    "/r:$frameworkDir\System.Xml.dll",
    "/r:$frameworkDir\System.Windows.Forms.dll"
)

Write-Host "[ZeroBox Build] Compiling standalone Windows GUI executable -> $outGuiExe"
& $csc /nologo /target:winexe /platform:anycpu /optimize+ /utf8output "/out:$outGuiExe" $refs $sources
if ($LASTEXITCODE -ne 0) { throw "GUI compilation failed with exit code $LASTEXITCODE" }

Write-Host "[ZeroBox Build] Compiling console self-test runner -> $outTestExe"
& $csc /nologo /target:exe /platform:anycpu /optimize+ /utf8output "/out:$outTestExe" $refs $sources
if ($LASTEXITCODE -ne 0) { throw "Self-test compilation failed with exit code $LASTEXITCODE" }

Write-Host "[ZeroBox Build] SUCCESS! Standalone executable built:"
Get-Item $outGuiExe | Select-Object FullName, Length, LastWriteTime
