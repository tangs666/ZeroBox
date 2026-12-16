$ErrorActionPreference = "Stop"
[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12

$androidDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$repoRoot = Split-Path -Parent $androidDir
$distDir = Join-Path $repoRoot "dist"
if (!(Test-Path $distDir)) { New-Item -ItemType Directory -Path $distDir -Force | Out-Null }

# Self-contained portable build tools directory on D:\ZeroBox\BuildTools (zero C: bloat!)
$toolsRoot = if (Test-Path "D:\ZeroBox") { "D:\ZeroBox\BuildTools" } else { Join-Path $repoRoot ".buildtools" }
if (!(Test-Path $toolsRoot)) { New-Item -ItemType Directory -Path $toolsRoot -Force | Out-Null }

$dlDir = Join-Path $toolsRoot "downloads"
if (!(Test-Path $dlDir)) { New-Item -ItemType Directory -Path $dlDir -Force | Out-Null }

function Download-IfMissing($url, $destFile) {
    if (Test-Path $destFile) {
        Write-Host "[Cache] Using existing $destFile"
        return
    }
    Write-Host "[Download] $url -> $destFile"
    & curl.exe -fL --retry 3 --connect-timeout 20 -o $destFile $url
    if ($LASTEXITCODE -ne 0) { throw "Download failed: $url" }
}

# 1. Portable JDK 17 (Microsoft OpenJDK 17 x64 zip - fast CDN globally & in China)
$jdkRoot = Join-Path $toolsRoot "jdk17"
$javacExe = Get-ChildItem $jdkRoot -Filter "javac.exe" -Recurse -ErrorAction SilentlyContinue | Select-Object -First 1
if (-not $javacExe) {
    $jdkZip = Join-Path $dlDir "jdk17.zip"
    Download-IfMissing "https://aka.ms/download-jdk/microsoft-jdk-17.0.13-windows-x64.zip" $jdkZip
    Write-Host "[Extract] JDK 17..."
    Expand-Archive -Path $jdkZip -DestinationPath $jdkRoot -Force
    $javacExe = Get-ChildItem $jdkRoot -Filter "javac.exe" -Recurse | Select-Object -First 1
}
$env:JAVA_HOME = Split-Path (Split-Path $javacExe.FullName -Parent) -Parent
Write-Host "[OK] JAVA_HOME = $env:JAVA_HOME"

# 2. Portable Gradle 8.7
$gradleRoot = Join-Path $toolsRoot "gradle"
$gradleBat = Get-ChildItem $gradleRoot -Filter "gradle.bat" -Recurse -ErrorAction SilentlyContinue | Select-Object -First 1
if (-not $gradleBat) {
    $gradleZip = Join-Path $dlDir "gradle-8.7-bin.zip"
    Download-IfMissing "https://mirrors.cloud.tencent.com/gradle/gradle-8.7-bin.zip" $gradleZip
    Write-Host "[Extract] Gradle 8.7..."
    Expand-Archive -Path $gradleZip -DestinationPath $gradleRoot -Force
    $gradleBat = Get-ChildItem $gradleRoot -Filter "gradle.bat" -Recurse | Select-Object -First 1
}
Write-Host "[OK] Gradle = $($gradleBat.FullName)"

function Download-FromMirrors($urls, $destFile) {
    if (Test-Path $destFile) {
        Write-Host "[Cache] Using existing $destFile"
        return
    }
    foreach ($url in $urls) {
        Write-Host "[Download] Trying $url -> $destFile"
        & curl.exe -fL --retry 2 --connect-timeout 15 -o $destFile $url
        if ($LASTEXITCODE -eq 0 -and (Test-Path $destFile) -and (Get-Item $destFile).Length -gt 1000000) {
            return
        }
        Remove-Item $destFile -Force -ErrorAction SilentlyContinue
    }
    throw "All mirrors failed for $destFile"
}

# 3. Portable Android SDK Command-Line Tools (official China mirror + Tencent mirror + Global)
$sdkRoot = Join-Path $toolsRoot "android-sdk"
$cmdlineLatest = Join-Path $sdkRoot "cmdline-tools\latest"
$sdkManager = Join-Path $cmdlineLatest "bin\sdkmanager.bat"
if (!(Test-Path $sdkManager)) {
    $cliZip = Join-Path $dlDir "cmdline-tools.zip"
    Download-FromMirrors @(
        "https://googledownloads.cn/android/repository/commandlinetools-win-11076708_latest.zip",
        "https://mirrors.cloud.tencent.com/AndroidSDK/commandlinetools-win-11076708_latest.zip",
        "https://dl.google.com/android/repository/commandlinetools-win-11076708_latest.zip"
    ) $cliZip
    $tmpCli = Join-Path $toolsRoot "tmp-cli"
    if (Test-Path $tmpCli) { Remove-Item $tmpCli -Recurse -Force }
    Write-Host "[Extract] Android Command-Line Tools..."
    Expand-Archive -Path $cliZip -DestinationPath $tmpCli -Force
    New-Item -ItemType Directory -Path (Split-Path $cmdlineLatest -Parent) -Force | Out-Null
    Move-Item -Path (Join-Path $tmpCli "cmdline-tools") -Destination $cmdlineLatest -Force
    Remove-Item $tmpCli -Recurse -Force -ErrorAction SilentlyContinue
}
$env:ANDROID_HOME = $sdkRoot
$env:ANDROID_SDK_ROOT = $sdkRoot
$env:PATH = "$env:JAVA_HOME\bin;$sdkRoot\platform-tools;$env:PATH"
Write-Host "[OK] ANDROID_HOME = $env:ANDROID_HOME"

# 4. Install Android SDK Platform 35 + Build-Tools 35.0.0 (via Tencent AndroidSDK proxy mirror if direct fails)
$platform35 = Join-Path $sdkRoot "platforms\android-35\android.jar"
$buildTools35 = Join-Path $sdkRoot "build-tools\35.0.0\apksigner.bat"
if (!(Test-Path $platform35) -or !(Test-Path $buildTools35)) {
    Write-Host "[SDK] Accepting Android SDK licenses and installing android-35 + build-tools;35.0.0..."
    $yesInput = ("y`n" * 20)
    $yesInput | & $sdkManager "--sdk_root=$sdkRoot" --licenses 2>$null | Out-Null
    & $sdkManager "--sdk_root=$sdkRoot" --no_https --proxy=http --proxy_host=mirrors.cloud.tencent.com --proxy_port=80 "platform-tools" "platforms;android-35" "build-tools;35.0.0"
    if ($LASTEXITCODE -ne 0) {
        Write-Host "[SDK] Retrying sdkmanager direct..."
        & $sdkManager "--sdk_root=$sdkRoot" "platform-tools" "platforms;android-35" "build-tools;35.0.0"
        if ($LASTEXITCODE -ne 0) { throw "sdkmanager failed with exit code $LASTEXITCODE" }
    }
}

# 5. Generate Release Signing Keystore (if not yet present)
$keystorePath = Join-Path $androidDir "app\zerobox-release.jks"
if (!(Test-Path $keystorePath)) {
    Write-Host "[Keystore] Generating release signing key -> $keystorePath"
    & "$env:JAVA_HOME\bin\keytool.exe" -genkeypair -v `
        -keystore $keystorePath `
        -alias zerobox `
        -keyalg RSA -keysize 2048 -validity 10000 `
        -storepass "ZeroBox2026!" -keypass "ZeroBox2026!" `
        -dname "CN=ZeroBox Sandbox, OU=Security, O=ZeroBox, L=Beijing, ST=BJ, C=CN"
    if ($LASTEXITCODE -ne 0) { throw "keytool failed" }
}

# 6. Mirror project to pure-ASCII staging path (prevents Windows AAPT2/AGP Unicode path issues)
$stageDir = Join-Path $toolsRoot "src-android"
if (Test-Path $stageDir) { Remove-Item $stageDir -Recurse -Force }
Copy-Item -Path $androidDir -Destination $stageDir -Recurse -Force

$escapedSdk = $sdkRoot.Replace("\", "\\")
Set-Content -Path (Join-Path $stageDir "local.properties") -Value "sdk.dir=$escapedSdk" -Encoding ASCII

$env:GRADLE_USER_HOME = Join-Path $toolsRoot "gradle-home"
Write-Host "[Build] Compiling signed Universal APK (Android 5.0 API 21 -> Android 15/16 API 35)..."
Push-Location $stageDir
try {
    & $gradleBat.FullName assembleRelease --no-daemon --stacktrace
    if ($LASTEXITCODE -ne 0) { throw "Gradle assembleRelease failed with exit code $LASTEXITCODE" }
} finally {
    Pop-Location
}

$builtApk = Join-Path $stageDir "app\build\outputs\apk\release\app-release.apk"
if (!(Test-Path $builtApk)) { throw "Expected APK not found at $builtApk" }

# Clean any older ZeroBox-Android-*.apk in dist/ so only the latest signed APK remains
Get-ChildItem -Path $distDir -Filter "ZeroBox-Android-*.apk" -ErrorAction SilentlyContinue | Remove-Item -Force -ErrorAction SilentlyContinue

$finalApk = Join-Path $distDir "ZeroBox-Android-v2.4.apk"
Copy-Item -Path $builtApk -Destination $finalApk -Force

Write-Host "[Verify] Checking APK signature with apksigner..."
& $buildTools35 verify --print-certs $finalApk
if ($LASTEXITCODE -ne 0) { throw "APK signature verification failed!" }

Write-Host ""
Write-Host "=== SUCCESS! Universal Standalone Android APK Built & Verified ===" -ForegroundColor Green
Get-Item $finalApk | Select-Object FullName, Length, LastWriteTime
