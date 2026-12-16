# ZeroBox Android One-Click No-Root ADB Work Profile Activator
# Use ONLY if a Chinese ROM (MIUI/HyperOS/ColorOS/OriginOS) blocks the built-in provisioning wizard
# due to Dual Apps / OEM restrictions. Requires USB Debugging enabled on phone; ZERO Root needed!

$ErrorActionPreference = "Stop"
$adb = "D:\ZeroBox\BuildTools\android-sdk\platform-tools\adb.exe"
if (!(Test-Path $adb)) { $adb = "adb" }

Write-Host "=== ZeroBox 安卓免 Root 电脑一键激活脚本 (适配小米/OPPO/vivo/华为等国产 ROM) ===" -ForegroundColor Cyan
& $adb devices

Write-Host "[1/3] 正在创建独立系统级 ZeroBox 沙盒用户空间..."
$out = & $adb shell pm create-user --profileOf 0 --managed ZeroBox
Write-Host $out
if ($out -match "id\s+(\d+)") {
    $uid = $Matches[1]
} else {
    throw "创建用户空间失败（请检查手机是否已开启「应用双开/手机分身/其他工作资料」，先关闭它们再重试）。原始输出: $out"
}

Write-Host "[2/3] 正在将 ZeroBox 同步安装至沙盒空间 User #$uid ..."
& $adb shell pm install-existing --user $uid com.zerobox.sandbox

Write-Host "[3/3] 正在授予 ZeroBox 沙盒 Profile Owner 隔离权限..."
& $adb shell dpm set-profile-owner --user $uid com.zerobox.sandbox/.core.ZeroBoxDeviceAdminReceiver
& $adb shell am start-user $uid

Write-Host ""
Write-Host "激活成功！请回到手机桌面打开带「公文包角标」的 ZeroBox 图标，点「一键验证真隔离」即可确认！" -ForegroundColor Green
Pause
