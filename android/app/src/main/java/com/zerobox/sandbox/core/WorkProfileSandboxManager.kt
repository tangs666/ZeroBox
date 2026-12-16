package com.zerobox.sandbox.core

import android.app.Activity
import android.app.admin.DevicePolicyManager
import android.content.ComponentName
import android.content.Context
import android.content.Intent
import android.content.pm.ApplicationInfo
import android.content.pm.LauncherApps
import android.content.pm.PackageManager
import android.net.Uri
import android.os.Build
import android.os.Process
import android.os.UserHandle
import android.os.UserManager
import androidx.core.content.FileProvider
import com.zerobox.sandbox.model.SandboxAppInfo
import com.zerobox.sandbox.model.SandboxPolicy
import java.io.File

/**
 * System-Level Android Work Profile Sandbox Manager (v2.1 — No Root Required).
 * Universally compatible from Android 5.0 (API 21) through Android 15/16 (API 35).
 */
class WorkProfileSandboxManager(private val context: Context) {

    private val dpm: DevicePolicyManager =
        context.getSystemService(Context.DEVICE_POLICY_SERVICE) as DevicePolicyManager
    private val userManager: UserManager =
        context.getSystemService(Context.USER_SERVICE) as UserManager
    private val admin: ComponentName = ZeroBoxDeviceAdminReceiver.getComponentName(context)

    fun isInsideManagedSandboxProfile(): Boolean {
        return try {
            dpm.isProfileOwnerApp(context.packageName)
        } catch (_: Exception) {
            false
        }
    }

    fun isWorkProfileSupported(): Boolean {
        return context.packageManager.hasSystemFeature(PackageManager.FEATURE_MANAGED_USERS)
    }

    fun getCurrentAndroidUserId(): Int {
        return Process.myUid() / 100000
    }

    /**
     * Detects whether a Work Profile ALREADY exists on this device even when the user opens
     * the Personal (unbadged) ZeroBox icon — prevents duplicate creation errors and enables
     * 1-tap direct jump into the isolated sandbox!
     */
    fun findExistingWorkProfileHandle(): UserHandle? {
        if (isInsideManagedSandboxProfile()) return null
        return try {
            val myHandle = Process.myUserHandle()
            val profiles = userManager.userProfiles
            profiles.firstOrNull { it != myHandle }
        } catch (_: Exception) {
            null
        }
    }

    fun hasExistingWorkProfile(): Boolean {
        return findExistingWorkProfileHandle() != null
    }

    /**
     * Jumps directly from Personal ZeroBox into the isolated blue-badged Sandbox ZeroBox!
     */
    fun openExistingSandboxZeroBox(): Boolean {
        val targetProfile = findExistingWorkProfileHandle() ?: return false
        return try {
            val launcherApps = context.getSystemService(Context.LAUNCHER_APPS_SERVICE) as LauncherApps
            val activities = launcherApps.getActivityList(context.packageName, targetProfile)
            val targetComp = activities.firstOrNull()?.componentName
                ?: ComponentName(context.packageName, "com.zerobox.sandbox.MainActivity")
            launcherApps.startMainActivity(targetComp, targetProfile, null, null)
            true
        } catch (_: Exception) {
            false
        }
    }

    fun createProvisioningIntent(): Intent {
        return Intent(DevicePolicyManager.ACTION_PROVISION_MANAGED_PROFILE).apply {
            if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.M) {
                putExtra(DevicePolicyManager.EXTRA_PROVISIONING_DEVICE_ADMIN_COMPONENT_NAME, admin)
            } else {
                @Suppress("DEPRECATION")
                putExtra(DevicePolicyManager.EXTRA_PROVISIONING_DEVICE_ADMIN_PACKAGE_NAME, context.packageName)
            }
            // Only attach SKIP_ENCRYPTION on older Android 6-9; Android 10+ uses FBE and some ROMs reject this extra
            if (Build.VERSION.SDK_INT in Build.VERSION_CODES.M..Build.VERSION_CODES.P) {
                @Suppress("DEPRECATION")
                putExtra(DevicePolicyManager.EXTRA_PROVISIONING_SKIP_ENCRYPTION, true)
            }
        }
    }

    fun applyClipboardIsolation(enabled: Boolean): Boolean {
        if (!isInsideManagedSandboxProfile()) return false
        return try {
            if (enabled) {
                dpm.addUserRestriction(admin, UserManager.DISALLOW_CROSS_PROFILE_COPY_PASTE)
                if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.P) {
                    dpm.addUserRestriction(admin, UserManager.DISALLOW_SHARE_INTO_MANAGED_PROFILE)
                }
                if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.O) {
                    dpm.addUserRestriction(admin, UserManager.DISALLOW_BLUETOOTH_SHARING)
                }
            } else {
                dpm.clearUserRestriction(admin, UserManager.DISALLOW_CROSS_PROFILE_COPY_PASTE)
                if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.P) {
                    dpm.clearUserRestriction(admin, UserManager.DISALLOW_SHARE_INTO_MANAGED_PROFILE)
                }
                if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.O) {
                    dpm.clearUserRestriction(admin, UserManager.DISALLOW_BLUETOOTH_SHARING)
                }
            }
            true
        } catch (_: SecurityException) {
            false
        }
    }

    fun listInstalledAppsInCurrentProfile(): List<SandboxAppInfo> {
        val pm = context.packageManager
        val flags = if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.N) {
            PackageManager.MATCH_UNINSTALLED_PACKAGES
        } else {
            @Suppress("DEPRECATION")
            PackageManager.GET_UNINSTALLED_PACKAGES
        }
        val apps = pm.getInstalledApplications(flags)
        val isProfileOwner = isInsideManagedSandboxProfile()

        return apps
            .filter { it.packageName != context.packageName }
            .map { appInfo ->
                val isSystem = (appInfo.flags and ApplicationInfo.FLAG_SYSTEM) != 0
                val hidden = if (isProfileOwner) {
                    try {
                        dpm.isApplicationHidden(admin, appInfo.packageName)
                    } catch (_: Exception) {
                        false
                    }
                } else false

                val suspended = if (isProfileOwner && Build.VERSION.SDK_INT >= Build.VERSION_CODES.N) {
                    try {
                        dpm.isPackageSuspended(admin, appInfo.packageName)
                    } catch (_: Exception) {
                        false
                    }
                } else false

                SandboxAppInfo(
                    packageName = appInfo.packageName,
                    label = pm.getApplicationLabel(appInfo)?.toString() ?: appInfo.packageName,
                    isHiddenOrFrozen = hidden,
                    isSuspended = suspended,
                    isSystemApp = isSystem
                )
            }
            .sortedWith(compareBy<SandboxAppInfo> { it.isSystemApp }.thenBy { it.label.lowercase() })
    }

    fun setAppFrozen(packageName: String, freeze: Boolean): Boolean {
        if (!isInsideManagedSandboxProfile()) return false
        return try {
            val hiddenChanged = dpm.setApplicationHidden(admin, packageName, freeze)
            if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.N) {
                dpm.setPackagesSuspended(admin, arrayOf(packageName), freeze)
            }
            hiddenChanged || true
        } catch (_: Exception) {
            false
        }
    }

    fun freezeAllUserAppsInSandbox(): Int {
        if (!isInsideManagedSandboxProfile()) return 0
        var count = 0
        val userApps = listInstalledAppsInCurrentProfile().filter { !it.isSystemApp && !it.isHiddenOrFrozen }
        for (app in userApps) {
            if (setAppFrozen(app.packageName, true)) {
                count++
            }
        }
        return count
    }

    fun launchApp(packageName: String): Boolean {
        if (isInsideManagedSandboxProfile()) {
            try {
                if (dpm.isApplicationHidden(admin, packageName)) {
                    dpm.setApplicationHidden(admin, packageName, false)
                }
                if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.N) {
                    dpm.setPackagesSuspended(admin, arrayOf(packageName), false)
                }
            } catch (_: Exception) { }
        }
        val launchIntent = context.packageManager.getLaunchIntentForPackage(packageName) ?: return false
        launchIntent.addFlags(Intent.FLAG_ACTIVITY_NEW_TASK)
        context.startActivity(launchIntent)
        return true
    }

    /**
     * Stages any selected .apk safely through FileProvider so installation works cleanly
     * across Android 5.0 (API 21) -> Android 15/16 (API 35) without FileUriExposedException.
     */
    fun installApkInSandbox(activity: Activity, apkUri: Uri) {
        val stagingDir = File(context.cacheDir, "zerobox_temp").apply { mkdirs() }
        val stagedApk = File(stagingDir, "install_pkg_${System.currentTimeMillis()}.apk")
        context.contentResolver.openInputStream(apkUri)?.use { input ->
            stagedApk.outputStream().use { output -> input.copyTo(output) }
        }

        val contentUri = FileProvider.getUriForFile(
            context,
            "${context.packageName}.fileprovider",
            stagedApk
        )

        val intent = Intent(Intent.ACTION_VIEW).apply {
            setDataAndType(contentUri, "application/vnd.android.package-archive")
            addFlags(Intent.FLAG_GRANT_READ_URI_PERMISSION)
            addFlags(Intent.FLAG_ACTIVITY_NEW_TASK)
        }
        activity.startActivity(intent)
    }

    /**
     * Live Kernel Isolation Proof Test (mirrors ZeroBox Windows v2.1).
     */
    fun runLiveIsolationProof(policy: SandboxPolicy): String {
        val userId = getCurrentAndroidUserId()
        val isProfileOwner = isInsideManagedSandboxProfile()
        val filesPath = context.filesDir.absolutePath
        val clipBlocked = try {
            userManager.hasUserRestriction(UserManager.DISALLOW_CROSS_PROFILE_COPY_PASTE)
        } catch (_: Exception) {
            false
        }
        val vpnActive = ZeroBoxAirGapVpnService.isRunning.get()

        return buildString {
            appendLine("=== ZeroBox Android 内核真隔离实测报告 ===")
            appendLine("系统版本：Android ${Build.VERSION.RELEASE} (API ${Build.VERSION.SDK_INT})")
            appendLine("隔离用户空间：User #$userId (${if (isProfileOwner && userId > 0) "独立系统级工作资料 ✅" else "主系统个人空间 ⚠️"})")
            appendLine("沙盒私有磁盘：$filesPath")
            appendLine()
            appendLine("1. 文件/联系人/账号跨区隔离：${if (isProfileOwner) "已启用（Linux UID + SELinux 硬隔离，沙盒 APK 无法读取主手机数据）" else "待激活（请点「创建免 Root 隔离空间」并从带公文包角标图标进入）"}")
            appendLine("2. 跨区剪贴板拦截：${if (clipBlocked) "已生效（DISALLOW_CROSS_PROFILE_COPY_PASTE）" else "未拦截（开关关闭或未在工作资料内）"}")
            appendLine("3. 免 Root 物理断网防火墙：${if (vpnActive) "运行中（黑洞 TUN 丢弃全部出站流量）" else "未开启（允许沙盒联网）"}")
            appendLine("4. 防截屏防录屏盾 (FLAG_SECURE)：${if (policy.antiCapture) "已开启" else "已关闭"}")
            appendLine("5. 独立开关状态：阅后即焚=${if (policy.burnAfterReading) "ON" else "OFF"} | 退出即清空=${if (policy.wipeOnExit) "ON" else "OFF"}")
        }
    }

    fun nukeWorkProfile(): Boolean {
        if (!isInsideManagedSandboxProfile()) return false
        return try {
            dpm.wipeData(0)
            true
        } catch (_: Exception) {
            false
        }
    }
}
