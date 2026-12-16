package com.zerobox.sandbox

import android.app.Activity
import android.content.Intent
import android.net.VpnService
import android.os.Build
import android.os.Bundle
import android.provider.OpenableColumns
import android.view.WindowManager
import android.widget.Toast
import androidx.activity.ComponentActivity
import androidx.activity.compose.setContent
import androidx.activity.result.contract.ActivityResultContracts
import androidx.compose.runtime.*
import com.zerobox.sandbox.core.CryptoVaultManager
import com.zerobox.sandbox.core.WorkProfileSandboxManager
import com.zerobox.sandbox.core.ZeroBoxAirGapVpnService
import com.zerobox.sandbox.data.PolicyRepository
import com.zerobox.sandbox.model.SandboxAppInfo
import com.zerobox.sandbox.model.SandboxPolicy
import com.zerobox.sandbox.ui.ZeroBoxApp
import com.zerobox.sandbox.ui.theme.ZeroBoxTheme
import com.zerobox.sandbox.ui.wipeWebViewState
import java.io.File

class MainActivity : ComponentActivity() {

    private lateinit var policyRepo: PolicyRepository
    private lateinit var workProfileManager: WorkProfileSandboxManager
    private lateinit var vaultManager: CryptoVaultManager

    private var policyState by mutableStateOf(SandboxPolicy())
    private var vpnRunningState by mutableStateOf(false)
    private var hasExistingWorkProfileState by mutableStateOf(false)
    private var appsState by mutableStateOf<List<SandboxAppInfo>>(emptyList())
    private var vaultRefreshSignal by mutableIntStateOf(0)

    private val provisioningLauncher = registerForActivityResult(
        ActivityResultContracts.StartActivityForResult()
    ) { result ->
        hasExistingWorkProfileState = workProfileManager.hasExistingWorkProfile()
        appsState = workProfileManager.listInstalledAppsInCurrentProfile()
        if (result.resultCode == Activity.RESULT_OK || hasExistingWorkProfileState) {
            Toast.makeText(this, "ZeroBox 隔离空间已就绪！点击按钮即可直接进入沙盒", Toast.LENGTH_LONG).show()
            workProfileManager.openExistingSandboxZeroBox()
        } else {
            Toast.makeText(this, "系统未完成隔离空间创建（如已存在其他工作资料，请先在系统账号设置中移除）", Toast.LENGTH_LONG).show()
        }
    }

    private val vpnPermissionLauncher = registerForActivityResult(
        ActivityResultContracts.StartActivityForResult()
    ) { result ->
        if (result.resultCode == Activity.RESULT_OK) {
            startAirGapVpnService()
        } else {
            updatePolicy(policyState.copy(networkAirGap = false))
            Toast.makeText(this, "未授予 VPN 权限，物理断网防火墙未启动", Toast.LENGTH_SHORT).show()
        }
    }

    private val apkPickerLauncher = registerForActivityResult(
        ActivityResultContracts.OpenDocument()
    ) { uri ->
        if (uri != null) {
            workProfileManager.installApkInSandbox(this, uri)
        }
    }

    private val vaultFilePickerLauncher = registerForActivityResult(
        ActivityResultContracts.OpenDocument()
    ) { uri ->
        if (uri != null && vaultManager.isUnlocked) {
            try {
                val fileName = resolveFileName(uri)
                val bytes = contentResolver.openInputStream(uri)?.use { it.readBytes() } ?: return@registerForActivityResult
                vaultManager.addEncryptedFileBytes(fileName, bytes)
                vaultRefreshSignal++
                Toast.makeText(this, "已 AES-256-GCM 加密导入: $fileName", Toast.LENGTH_SHORT).show()
            } catch (e: Exception) {
                Toast.makeText(this, "导入失败: ${e.message}", Toast.LENGTH_LONG).show()
            }
        }
    }

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)

        policyRepo = PolicyRepository(this)
        workProfileManager = WorkProfileSandboxManager(this)
        vaultManager = CryptoVaultManager(this)

        policyState = policyRepo.loadPolicy()
        vpnRunningState = ZeroBoxAirGapVpnService.isRunning.get()
        hasExistingWorkProfileState = workProfileManager.hasExistingWorkProfile()
        applyWindowSecurityFlag(policyState.antiCapture)
        appsState = workProfileManager.listInstalledAppsInCurrentProfile()

        setContent {
            ZeroBoxTheme {
                ZeroBoxApp(
                    policy = policyState,
                    isInsideWorkProfile = workProfileManager.isInsideManagedSandboxProfile(),
                    hasExistingWorkProfile = hasExistingWorkProfileState,
                    androidUserId = workProfileManager.getCurrentAndroidUserId(),
                    isWorkProfileSupported = workProfileManager.isWorkProfileSupported(),
                    isAirGapVpnRunning = vpnRunningState,
                    installedApps = appsState,
                    vault = vaultManager,
                    vaultRefreshSignal = vaultRefreshSignal,
                    onPolicyChange = { newPolicy -> updatePolicy(newPolicy) },
                    onToggleAirGap = { enabled -> handleAirGapToggle(enabled) },
                    onProvisionWorkProfile = { launchWorkProfileProvisioning() },
                    onOpenExistingSandbox = {
                        if (!workProfileManager.openExistingSandboxZeroBox()) {
                            Toast.makeText(this, "请从桌面直接点击带蓝色公文包角标的 ZeroBox 图标进入", Toast.LENGTH_LONG).show()
                        }
                    },
                    onVerifyIsolation = { workProfileManager.runLiveIsolationProof(policyState) },
                    onRefreshApps = { appsState = workProfileManager.listInstalledAppsInCurrentProfile() },
                    onInstallApk = { apkPickerLauncher.launch(arrayOf("application/vnd.android.package-archive")) },
                    onLaunchApp = { pkg ->
                        if (!workProfileManager.launchApp(pkg)) {
                            Toast.makeText(this, "无法启动 $pkg", Toast.LENGTH_SHORT).show()
                        }
                    },
                    onToggleFreeze = { pkg, freeze ->
                        workProfileManager.setAppFrozen(pkg, freeze)
                        appsState = workProfileManager.listInstalledAppsInCurrentProfile()
                    },
                    onFreezeAll = {
                        val count = workProfileManager.freezeAllUserAppsInSandbox()
                        appsState = workProfileManager.listInstalledAppsInCurrentProfile()
                        Toast.makeText(this, "已冻结 $count 个沙盒应用（零后台自启）", Toast.LENGTH_SHORT).show()
                    },
                    onNukeWorkProfile = {
                        workProfileManager.nukeWorkProfile()
                    },
                    onImportVaultFile = {
                        vaultFilePickerLauncher.launch(arrayOf("*/*"))
                    },
                    onWipeBrowserNow = {
                        wipeWebViewState(null)
                        Toast.makeText(this, "隔离浏览器 Cookie/缓存/历史已全部清空", Toast.LENGTH_SHORT).show()
                    },
                    onPanicNuke = {
                        performPanicCleanup()
                    }
                )
            }
        }
    }

    override fun onResume() {
        super.onResume()
        hasExistingWorkProfileState = workProfileManager.hasExistingWorkProfile()
        vpnRunningState = ZeroBoxAirGapVpnService.isRunning.get()
    }

    private fun updatePolicy(newPolicy: SandboxPolicy) {
        policyState = newPolicy
        policyRepo.savePolicy(newPolicy)
        applyWindowSecurityFlag(newPolicy.antiCapture)
        workProfileManager.applyClipboardIsolation(newPolicy.clipboardIsolation)
    }

    private fun applyWindowSecurityFlag(antiCapture: Boolean) {
        if (antiCapture) {
            window.addFlags(WindowManager.LayoutParams.FLAG_SECURE)
        } else {
            window.clearFlags(WindowManager.LayoutParams.FLAG_SECURE)
        }
    }

    private fun handleAirGapToggle(enabled: Boolean) {
        updatePolicy(policyState.copy(networkAirGap = enabled))
        if (enabled) {
            val prepIntent = VpnService.prepare(this)
            if (prepIntent != null) {
                vpnPermissionLauncher.launch(prepIntent)
            } else {
                startAirGapVpnService()
            }
        } else {
            stopAirGapVpnService()
        }
    }

    private fun startAirGapVpnService() {
        val intent = Intent(this, ZeroBoxAirGapVpnService::class.java).apply {
            action = ZeroBoxAirGapVpnService.ACTION_START
        }
        if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.O) {
            startForegroundService(intent)
        } else {
            startService(intent)
        }
        vpnRunningState = true
    }

    private fun stopAirGapVpnService() {
        val intent = Intent(this, ZeroBoxAirGapVpnService::class.java).apply {
            action = ZeroBoxAirGapVpnService.ACTION_STOP
        }
        startService(intent)
        vpnRunningState = false
    }

    private fun launchWorkProfileProvisioning() {
        try {
            // CRITICAL: Android ManagedProvisioning requires startActivityForResult (not startActivity)
            // so Activity.getCallingPackage() is non-null and matches EXTRA_PROVISIONING_DEVICE_ADMIN_COMPONENT_NAME!
            provisioningLauncher.launch(workProfileManager.createProvisioningIntent())
        } catch (e: Exception) {
            Toast.makeText(this, "当前设备 ROM 限制了标准 Work Profile 创建: ${e.message}", Toast.LENGTH_LONG).show()
        }
    }

    private fun performPanicCleanup() {
        wipeWebViewState(null)
        CryptoVaultManager.secureShredDirectory(File(cacheDir, "zerobox_temp"))
        val frozen = workProfileManager.freezeAllUserAppsInSandbox()
        appsState = workProfileManager.listInstalledAppsInCurrentProfile()
        Toast.makeText(this, "核爆清理完成：缓存已粉碎，已冻结 $frozen 个沙盒应用", Toast.LENGTH_LONG).show()
    }

    private fun resolveFileName(uri: android.net.Uri): String {
        contentResolver.query(uri, null, null, null, null)?.use { cursor ->
            val idx = cursor.getColumnIndex(OpenableColumns.DISPLAY_NAME)
            if (idx >= 0 && cursor.moveToFirst()) {
                return cursor.getString(idx)
            }
        }
        return "vault_file.bin"
    }

    /**
     * Strictly obeys the independent Wipe-on-Exit and Auto-Freeze switches when leaving ZeroBox!
     */
    override fun onDestroy() {
        if (policyState.wipeOnExit) {
            wipeWebViewState(null)
            CryptoVaultManager.secureShredDirectory(File(cacheDir, "zerobox_temp"))
        }
        if (policyState.autoFreezeOnExit && workProfileManager.isInsideManagedSandboxProfile()) {
            workProfileManager.freezeAllUserAppsInSandbox()
        }
        super.onDestroy()
    }
}
