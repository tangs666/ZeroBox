package com.zerobox.sandbox.ui

import androidx.compose.foundation.BorderStroke
import androidx.compose.foundation.background
import androidx.compose.foundation.layout.*
import androidx.compose.foundation.lazy.LazyColumn
import androidx.compose.foundation.lazy.items
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.material3.*
import androidx.compose.runtime.*
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import com.zerobox.sandbox.model.SandboxAppInfo
import com.zerobox.sandbox.ui.theme.*

@Composable
fun AppSandboxScreen(
    isInsideWorkProfile: Boolean,
    hasExistingWorkProfile: Boolean,
    androidUserId: Int,
    apps: List<SandboxAppInfo>,
    onRefreshApps: () -> Unit,
    onInstallApk: () -> Unit,
    onOpenBrowserTab: () -> Unit,
    onVerifyIsolation: () -> String,
    onProvisionWorkProfile: () -> Unit,
    onOpenExistingSandbox: () -> Unit,
    onLaunchApp: (String) -> Unit,
    onToggleFreeze: (String, Boolean) -> Unit,
    onFreezeAll: () -> Unit,
    onNukeWorkProfile: () -> Unit
) {
    var showSystemApps by remember { mutableStateOf(false) }
    var showNukeDialog by remember { mutableStateOf(false) }
    var proofReport by remember { mutableStateOf<String?>(null) }

    val filteredApps = remember(apps, showSystemApps) {
        apps.filter { showSystemApps || !it.isSystemApp }
    }

    Column(
        modifier = Modifier
            .fillMaxSize()
            .background(BgBase)
            .padding(14.dp)
    ) {
        // Workspace Playground Banner (Mirrors Windows ZeroBox v2.1)
        Card(
            colors = CardDefaults.cardColors(containerColor = BgCard),
            border = BorderStroke(1.dp, if (isInsideWorkProfile || hasExistingWorkProfile) AccentEmerald else AccentAmber),
            shape = RoundedCornerShape(14.dp)
        ) {
            Column(modifier = Modifier.padding(14.dp)) {
                Row(
                    modifier = Modifier.fillMaxWidth(),
                    horizontalArrangement = Arrangement.SpaceBetween,
                    verticalAlignment = Alignment.CenterVertically
                ) {
                    Text(
                        text = when {
                            isInsideWorkProfile -> "沙盒游乐场已激活 (User #$androidUserId)"
                            hasExistingWorkProfile -> "隔离沙盒已创建就绪！"
                            else -> "沙盒游乐场（待创建隔离区）"
                        },
                        color = if (isInsideWorkProfile || hasExistingWorkProfile) AccentEmerald else AccentAmber,
                        fontWeight = FontWeight.Bold,
                        fontSize = 15.sp
                    )
                    StatusPill(
                        text = when {
                            isInsideWorkProfile -> "免 Root 真隔离"
                            hasExistingWorkProfile -> "点击进入沙盒"
                            else -> "未创建隔离区"
                        },
                        color = if (isInsideWorkProfile || hasExistingWorkProfile) AccentEmerald else AccentAmber
                    )
                }

                Spacer(Modifier.height(5.dp))
                Text(
                    when {
                        isInsideWorkProfile ->
                            "当前处于 Android 系统级独立工作资料空间：可安装任意 APK 随便造，与真机相册、联系人、文件、账号彻底隔开！"
                        hasExistingWorkProfile ->
                            "检测到你的手机已经成功创建了 ZeroBox 隔离沙盒！无需重复创建，直接点下方按钮一键跳入隔离沙盒空间即可。"
                        else ->
                            "点击下方「一键创建免 Root 隔离空间」，创建完成后即可直接进入独立隔离沙盒安装任意 APK 随便造。"
                    },
                    color = TextSecondary,
                    fontSize = 12.sp,
                    lineHeight = 17.sp
                )

                Spacer(Modifier.height(10.dp))

                // Quick Playground Dock Row 1
                Row(horizontalArrangement = Arrangement.spacedBy(8.dp), modifier = Modifier.fillMaxWidth()) {
                    if (isInsideWorkProfile) {
                        Button(
                            onClick = onInstallApk,
                            colors = ButtonDefaults.buttonColors(containerColor = AccentCyan, contentColor = Color(0xFF071018)),
                            modifier = Modifier.weight(1f),
                            shape = RoundedCornerShape(9.dp)
                        ) { Text("安装本地 APK", fontSize = 12.sp, fontWeight = FontWeight.Bold) }

                        Button(
                            onClick = onOpenBrowserTab,
                            colors = ButtonDefaults.buttonColors(containerColor = AccentEmerald, contentColor = Color(0xFF071018)),
                            modifier = Modifier.weight(1f),
                            shape = RoundedCornerShape(9.dp)
                        ) { Text("打开隔离浏览器", fontSize = 12.sp, fontWeight = FontWeight.Bold) }
                    } else if (hasExistingWorkProfile) {
                        Button(
                            onClick = onOpenExistingSandbox,
                            colors = ButtonDefaults.buttonColors(containerColor = AccentEmerald, contentColor = Color(0xFF071018)),
                            modifier = Modifier.weight(1f),
                            shape = RoundedCornerShape(9.dp)
                        ) { Text("直接进入 ZeroBox 隔离沙盒 →", fontWeight = FontWeight.Bold) }
                    } else {
                        Button(
                            onClick = onProvisionWorkProfile,
                            colors = ButtonDefaults.buttonColors(containerColor = AccentCyan, contentColor = Color(0xFF071018)),
                            modifier = Modifier.weight(1f),
                            shape = RoundedCornerShape(9.dp)
                        ) { Text("一键创建免 Root 隔离空间", fontWeight = FontWeight.Bold) }
                    }
                }

                Spacer(Modifier.height(8.dp))

                // Quick Playground Dock Row 2: Live Isolation Proof + Freeze All
                Row(horizontalArrangement = Arrangement.spacedBy(8.dp), modifier = Modifier.fillMaxWidth()) {
                    OutlinedButton(
                        onClick = { proofReport = onVerifyIsolation() },
                        border = BorderStroke(1.dp, AccentEmerald),
                        modifier = Modifier.weight(1f),
                        shape = RoundedCornerShape(9.dp)
                    ) { Text("一键验证真隔离", color = AccentEmerald, fontSize = 12.sp, fontWeight = FontWeight.Bold) }

                    if (isInsideWorkProfile) {
                        OutlinedButton(
                            onClick = onFreezeAll,
                            border = BorderStroke(1.dp, AccentAmber),
                            modifier = Modifier.weight(1f),
                            shape = RoundedCornerShape(9.dp)
                        ) { Text("一键全部冻结", color = AccentAmber, fontSize = 12.sp, fontWeight = FontWeight.Bold) }
                    } else {
                        OutlinedButton(
                            onClick = onOpenBrowserTab,
                            border = BorderStroke(1.dp, AccentCyan),
                            modifier = Modifier.weight(1f),
                            shape = RoundedCornerShape(9.dp)
                        ) { Text("打开隔离浏览器", color = AccentCyan, fontSize = 12.sp, fontWeight = FontWeight.Bold) }
                    }
                }

                if (isInsideWorkProfile) {
                    Spacer(Modifier.height(6.dp))
                    Row(
                        modifier = Modifier.fillMaxWidth(),
                        horizontalArrangement = Arrangement.SpaceBetween,
                        verticalAlignment = Alignment.CenterVertically
                    ) {
                        Row(verticalAlignment = Alignment.CenterVertically) {
                            Checkbox(checked = showSystemApps, onCheckedChange = { showSystemApps = it })
                            Text("显示系统应用", color = TextSecondary, fontSize = 12.sp)
                        }
                        TextButton(onClick = { showNukeDialog = true }) {
                            Text("清空并销毁整个沙盒", color = AccentCrimson, fontWeight = FontWeight.Bold, fontSize = 12.sp)
                        }
                    }
                }
            }
        }

        Spacer(Modifier.height(10.dp))

        Row(
            modifier = Modifier.fillMaxWidth(),
            horizontalArrangement = Arrangement.SpaceBetween,
            verticalAlignment = Alignment.CenterVertically
        ) {
            Text("沙盒内已装软件 (${filteredApps.size})", color = TextSecondary, fontSize = 12.5.sp, fontWeight = FontWeight.SemiBold)
            TextButton(onClick = onRefreshApps) { Text("刷新列表", color = AccentCyan, fontSize = 12.sp) }
        }

        LazyColumn(
            verticalArrangement = Arrangement.spacedBy(8.dp),
            modifier = Modifier.fillMaxSize()
        ) {
            items(filteredApps, key = { it.packageName }) { app ->
                Card(
                    colors = CardDefaults.cardColors(containerColor = BgCard),
                    border = BorderStroke(1.dp, if (app.isHiddenOrFrozen) AccentAmber.copy(alpha = 0.45f) else BorderSubtle),
                    shape = RoundedCornerShape(10.dp)
                ) {
                    Row(
                        modifier = Modifier
                            .fillMaxWidth()
                            .padding(12.dp),
                        verticalAlignment = Alignment.CenterVertically
                    ) {
                        Column(modifier = Modifier.weight(1f)) {
                            Text(app.label, color = TextPrimary, fontWeight = FontWeight.SemiBold, fontSize = 14.sp)
                            Text(app.packageName, color = TextMuted, fontSize = 11.sp)
                            if (app.isHiddenOrFrozen || app.isSuspended) {
                                Text("已冻结（零后台自启与唤醒）", color = AccentAmber, fontSize = 11.sp, fontWeight = FontWeight.Bold)
                            }
                        }
                        Row(horizontalArrangement = Arrangement.spacedBy(6.dp)) {
                            OutlinedButton(
                                onClick = { onLaunchApp(app.packageName) },
                                border = BorderStroke(1.dp, AccentCyan),
                                contentPadding = PaddingValues(horizontal = 10.dp, vertical = 4.dp)
                            ) { Text("启动", color = AccentCyan, fontSize = 12.sp) }

                            if (isInsideWorkProfile) {
                                OutlinedButton(
                                    onClick = { onToggleFreeze(app.packageName, !app.isHiddenOrFrozen) },
                                    border = BorderStroke(1.dp, if (app.isHiddenOrFrozen) AccentEmerald else AccentAmber),
                                    contentPadding = PaddingValues(horizontal = 10.dp, vertical = 4.dp)
                                ) {
                                    Text(
                                        if (app.isHiddenOrFrozen) "解冻" else "冻结",
                                        color = if (app.isHiddenOrFrozen) AccentEmerald else AccentAmber,
                                        fontSize = 12.sp
                                    )
                                }
                            }
                        }
                    }
                }
            }
        }
    }

    proofReport?.let { report ->
        AlertDialog(
            onDismissRequest = { proofReport = null },
            containerColor = BgCard,
            title = { Text("ZeroBox 真隔离实时验证", color = AccentEmerald, fontWeight = FontWeight.Bold) },
            text = { Text(report, color = TextPrimary, fontSize = 12.5.sp, lineHeight = 19.sp) },
            confirmButton = {
                Button(onClick = { proofReport = null }) { Text("知道了") }
            }
        )
    }

    if (showNukeDialog) {
        AlertDialog(
            onDismissRequest = { showNukeDialog = false },
            containerColor = BgCard,
            title = { Text("核爆销毁整个工作资料沙盒？", color = AccentCrimson, fontWeight = FontWeight.Bold) },
            text = {
                Text(
                    "此操作将调用 Android DevicePolicyManager.wipeData(0)，永久抹除整个隔离沙盒空间内的所有 APK 与数据（完全不影响你的手机主系统）。是否确认？",
                    color = TextSecondary
                )
            },
            confirmButton = {
                Button(
                    onClick = {
                        showNukeDialog = false
                        onNukeWorkProfile()
                    },
                    colors = ButtonDefaults.buttonColors(containerColor = AccentCrimson)
                ) { Text("确认抹除沙盒") }
            },
            dismissButton = {
                TextButton(onClick = { showNukeDialog = false }) { Text("取消", color = TextSecondary) }
            }
        )
    }
}
