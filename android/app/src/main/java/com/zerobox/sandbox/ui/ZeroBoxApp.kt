package com.zerobox.sandbox.ui

import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.padding
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.filled.Apps
import androidx.compose.material.icons.filled.Lock
import androidx.compose.material.icons.filled.Public
import androidx.compose.material.icons.filled.Shield
import androidx.compose.material3.*
import androidx.compose.runtime.*
import androidx.compose.ui.Modifier
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.unit.sp
import com.zerobox.sandbox.core.CryptoVaultManager
import com.zerobox.sandbox.model.SandboxAppInfo
import com.zerobox.sandbox.model.SandboxPolicy
import com.zerobox.sandbox.ui.theme.*

@OptIn(ExperimentalMaterial3Api::class)
@Composable
fun ZeroBoxApp(
    policy: SandboxPolicy,
    isInsideWorkProfile: Boolean,
    hasExistingWorkProfile: Boolean,
    androidUserId: Int,
    isWorkProfileSupported: Boolean,
    isAirGapVpnRunning: Boolean,
    installedApps: List<SandboxAppInfo>,
    vault: CryptoVaultManager,
    vaultRefreshSignal: Int,
    onPolicyChange: (SandboxPolicy) -> Unit,
    onToggleAirGap: (Boolean) -> Unit,
    onProvisionWorkProfile: () -> Unit,
    onOpenExistingSandbox: () -> Unit,
    onVerifyIsolation: () -> String,
    onRefreshApps: () -> Unit,
    onInstallApk: () -> Unit,
    onLaunchApp: (String) -> Unit,
    onToggleFreeze: (String, Boolean) -> Unit,
    onFreezeAll: () -> Unit,
    onNukeWorkProfile: () -> Unit,
    onImportVaultFile: () -> Unit,
    onWipeBrowserNow: () -> Unit,
    onPanicNuke: () -> Unit
) {
    var selectedTab by remember { mutableIntStateOf(0) }

    Scaffold(
        containerColor = BgBase,
        topBar = {
            TopAppBar(
                title = {
                    Text(
                        "ZEROBOX v2.4 零界沙盒",
                        color = AccentCyan,
                        fontWeight = FontWeight.ExtraBold,
                        fontSize = 18.sp
                    )
                },
                colors = TopAppBarDefaults.topAppBarColors(containerColor = BgSurface)
            )
        },
        bottomBar = {
            NavigationBar(containerColor = BgSurface) {
                NavigationBarItem(
                    selected = selectedTab == 0,
                    onClick = { selectedTab = 0; onRefreshApps() },
                    icon = { Icon(Icons.Default.Apps, contentDescription = null) },
                    label = { Text("沙盒游乐场", fontSize = 11.sp) }
                )
                NavigationBarItem(
                    selected = selectedTab == 1,
                    onClick = { selectedTab = 1 },
                    icon = { Icon(Icons.Default.Shield, contentDescription = null) },
                    label = { Text("独立开关", fontSize = 11.sp) }
                )
                NavigationBarItem(
                    selected = selectedTab == 2,
                    onClick = { selectedTab = 2 },
                    icon = { Icon(Icons.Default.Public, contentDescription = null) },
                    label = { Text("隔离浏览", fontSize = 11.sp) }
                )
                NavigationBarItem(
                    selected = selectedTab == 3,
                    onClick = { selectedTab = 3 },
                    icon = { Icon(Icons.Default.Lock, contentDescription = null) },
                    label = { Text("加密保险箱", fontSize = 11.sp) }
                )
            }
        }
    ) { innerPadding ->
        Box(modifier = Modifier.padding(innerPadding)) {
            when (selectedTab) {
                0 -> AppSandboxScreen(
                    isInsideWorkProfile = isInsideWorkProfile,
                    hasExistingWorkProfile = hasExistingWorkProfile,
                    androidUserId = androidUserId,
                    apps = installedApps,
                    onRefreshApps = onRefreshApps,
                    onInstallApk = onInstallApk,
                    onOpenBrowserTab = { selectedTab = 2 },
                    onVerifyIsolation = onVerifyIsolation,
                    onProvisionWorkProfile = onProvisionWorkProfile,
                    onOpenExistingSandbox = onOpenExistingSandbox,
                    onLaunchApp = onLaunchApp,
                    onToggleFreeze = onToggleFreeze,
                    onFreezeAll = onFreezeAll,
                    onNukeWorkProfile = onNukeWorkProfile
                )
                1 -> DashboardScreen(
                    policy = policy,
                    isInsideWorkProfile = isInsideWorkProfile,
                    hasExistingWorkProfile = hasExistingWorkProfile,
                    isWorkProfileSupported = isWorkProfileSupported,
                    isAirGapVpnRunning = isAirGapVpnRunning,
                    onPolicyChange = onPolicyChange,
                    onToggleAirGap = onToggleAirGap,
                    onProvisionWorkProfile = onProvisionWorkProfile,
                    onOpenExistingSandbox = onOpenExistingSandbox,
                    onPanicNuke = onPanicNuke
                )
                2 -> BrowserScreen(
                    policy = policy,
                    onWipeBrowserNow = onWipeBrowserNow
                )
                3 -> VaultScreen(
                    vault = vault,
                    policy = policy,
                    onImportFileClick = onImportVaultFile,
                    vaultRefreshSignal = vaultRefreshSignal
                )
            }
        }
    }
}
