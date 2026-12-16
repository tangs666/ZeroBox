package com.zerobox.sandbox.ui

import androidx.compose.foundation.BorderStroke
import androidx.compose.foundation.background
import androidx.compose.foundation.layout.*
import androidx.compose.foundation.lazy.LazyColumn
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.material3.*
import androidx.compose.runtime.*
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import com.zerobox.sandbox.model.SandboxPolicy
import com.zerobox.sandbox.ui.theme.*

@Composable
fun DashboardScreen(
    policy: SandboxPolicy,
    isInsideWorkProfile: Boolean,
    hasExistingWorkProfile: Boolean,
    isWorkProfileSupported: Boolean,
    isAirGapVpnRunning: Boolean,
    onPolicyChange: (SandboxPolicy) -> Unit,
    onToggleAirGap: (Boolean) -> Unit,
    onProvisionWorkProfile: () -> Unit,
    onOpenExistingSandbox: () -> Unit,
    onPanicNuke: () -> Unit
) {
    var showPanicConfirm by remember { mutableStateOf(false) }

    LazyColumn(
        modifier = Modifier
            .fillMaxSize()
            .background(BgBase)
            .padding(horizontal = 16.dp),
        verticalArrangement = Arrangement.spacedBy(12.dp),
        contentPadding = PaddingValues(vertical = 14.dp)
    ) {
        item {
            Card(
                colors = CardDefaults.cardColors(containerColor = BgCard),
                border = BorderStroke(1.dp, if (isInsideWorkProfile) AccentEmerald else AccentCyan),
                shape = RoundedCornerShape(14.dp)
            ) {
                Column(modifier = Modifier.padding(16.dp)) {
                    Row(
                        modifier = Modifier.fillMaxWidth(),
                        horizontalArrangement = Arrangement.SpaceBetween,
                        verticalAlignment = Alignment.CenterVertically
                    ) {
                        Text(
                            text = if (isInsideWorkProfile) "系统级工作资料沙盒已激活" else "个人空间控制模式",
                            color = if (isInsideWorkProfile) AccentEmerald else AccentCyan,
                            fontWeight = FontWeight.Bold,
                            fontSize = 16.sp
                        )
                        StatusPill(
                            text = if (isInsideWorkProfile) "免 Root 真隔离" else "未进入隔离区",
                            color = if (isInsideWorkProfile) AccentEmerald else AccentAmber
                        )
                    }
                    Spacer(Modifier.height(6.dp))
                    Text(
                        text = if (isInsideWorkProfile)
                            "当前运行于 Android 独立 Linux 用户空间（Work Profile）。所有安装的 APK、存储文件与宿主手机系统完全隔离。"
                        else
                            "点击下方按钮创建免 Root 系统级隔离空间（参考 Shelter / Insular 原理），创建后请从桌面带公文包角标的 ZeroBox 启动。",
                        color = TextSecondary,
                        fontSize = 12.5.sp,
                        lineHeight = 18.sp
                    )
                    if (!isInsideWorkProfile && hasExistingWorkProfile) {
                        Spacer(Modifier.height(10.dp))
                        Button(
                            onClick = onOpenExistingSandbox,
                            colors = ButtonDefaults.buttonColors(containerColor = AccentEmerald, contentColor = Color(0xFF071018)),
                            shape = RoundedCornerShape(10.dp),
                            modifier = Modifier.fillMaxWidth()
                        ) {
                            Text("隔离沙盒已就绪 · 一键直接进入 →", fontWeight = FontWeight.Bold)
                        }
                    } else if (!isInsideWorkProfile && isWorkProfileSupported) {
                        Spacer(Modifier.height(10.dp))
                        Button(
                            onClick = onProvisionWorkProfile,
                            colors = ButtonDefaults.buttonColors(containerColor = AccentCyan, contentColor = Color(0xFF071018)),
                            shape = RoundedCornerShape(10.dp),
                            modifier = Modifier.fillMaxWidth()
                        ) {
                            Text("一键创建系统级隔离沙盒（免 Root）", fontWeight = FontWeight.Bold)
                        }
                    }
                }
            }
        }

        item {
            Text(
                text = "独立安全策略开关（非锁定，随时可独立启停）",
                color = AccentCyan,
                fontWeight = FontWeight.Bold,
                fontSize = 13.5.sp,
                modifier = Modifier.padding(top = 4.dp)
            )
        }

        item {
            PolicySwitchCard(
                title = "阅后即焚 (Burn After Reading)",
                description = "开启后：查看加密保险箱中的笔记或文件后立即 3-Pass 彻底粉碎；关闭后：可反复阅读并保留密文。",
                checked = policy.burnAfterReading,
                accent = AccentAmber,
                statusText = if (policy.burnAfterReading) "已开启：查看即永久粉碎" else "已关闭：查看后保留密文",
                onCheckedChange = { onPolicyChange(policy.copy(burnAfterReading = it)) }
            )
        }

        item {
            PolicySwitchCard(
                title = "退出即清空 (Wipe On Exit)",
                description = "开启后：退出 ZeroBox 时自动清空隔离浏览器 Cookie/历史/缓存并粉碎临时解密目录；关闭后：保留隔离状态供下次续用。",
                checked = policy.wipeOnExit,
                accent = AccentCrimson,
                statusText = if (policy.wipeOnExit) "已开启：退出自动粉碎临时痕迹" else "已关闭：退出保留沙盒状态",
                onCheckedChange = { onPolicyChange(policy.copy(wipeOnExit = it)) }
            )
        }

        item {
            PolicySwitchCard(
                title = "物理断网隔离 (Air-Gap VPN)",
                description = "开启后：启动免 Root 本地回环 VPN 黑洞防火墙，将全部出站数据包在本地丢弃，测毒/防泄密零外联。",
                checked = policy.networkAirGap,
                accent = AccentCyan,
                statusText = if (isAirGapVpnRunning) "VPN 黑洞已运行：完全断网" else if (policy.networkAirGap) "策略已开启：待授权 VPN" else "已关闭：允许沙盒内联网",
                onCheckedChange = onToggleAirGap
            )
        }

        item {
            PolicySwitchCard(
                title = "跨区剪贴板与分享隔离",
                description = "开启后：通过系统 DevicePolicyManager 阻断沙盒工作资料与主系统之间的剪贴板复制粘贴和跨区分享。",
                checked = policy.clipboardIsolation,
                accent = AccentEmerald,
                statusText = if (policy.clipboardIsolation) "已开启：禁止跨边界剪贴板泄露" else "已关闭：允许剪贴板互通",
                onCheckedChange = { onPolicyChange(policy.copy(clipboardIsolation = it)) }
            )
        }

        item {
            PolicySwitchCard(
                title = "防截屏 / 防录屏盾 (FLAG_SECURE)",
                description = "开启后：系统级禁止第三方截屏、录屏及最近任务栏预览界面暴露隐私内容。",
                checked = policy.antiCapture,
                accent = AccentPurple,
                statusText = if (policy.antiCapture) "已开启：窗口内容禁止截屏录屏" else "已关闭：允许正常截屏",
                onCheckedChange = { onPolicyChange(policy.copy(antiCapture = it)) }
            )
        }

        item {
            PolicySwitchCard(
                title = "退出时自动冻结沙盒内全部应用",
                description = "开启后：离开 ZeroBox 时自动调用系统 API 冻结沙盒内所有第三方 APK，彻底杜绝后台自启与唤醒。",
                checked = policy.autoFreezeOnExit,
                accent = AccentEmerald,
                statusText = if (policy.autoFreezeOnExit) "已开启：退出即冻结全部沙盒 APP" else "已关闭：保持应用活跃状态",
                onCheckedChange = { onPolicyChange(policy.copy(autoFreezeOnExit = it)) }
            )
        }

        item {
            Button(
                onClick = { showPanicConfirm = true },
                colors = ButtonDefaults.buttonColors(containerColor = AccentCrimson, contentColor = Color.White),
                shape = RoundedCornerShape(12.dp),
                modifier = Modifier
                    .fillMaxWidth()
                    .height(48.dp)
            ) {
                Text("核爆一键清空临时痕迹与浏览器缓存", fontWeight = FontWeight.Bold)
            }
        }
    }

    if (showPanicConfirm) {
        AlertDialog(
            onDismissRequest = { showPanicConfirm = false },
            containerColor = BgCard,
            title = { Text("确认执行核爆清理？", color = AccentCrimson, fontWeight = FontWeight.Bold) },
            text = {
                Text(
                    "将立即清空隔离浏览器全部 Cookie/缓存/存储，3-Pass 粉碎所有临时解密文件，并在沙盒空间内冻结所有第三方应用（保留加密保险箱密文）。",
                    color = TextSecondary
                )
            },
            confirmButton = {
                Button(
                    onClick = {
                        showPanicConfirm = false
                        onPanicNuke()
                    },
                    colors = ButtonDefaults.buttonColors(containerColor = AccentCrimson)
                ) { Text("立即销毁") }
            },
            dismissButton = {
                TextButton(onClick = { showPanicConfirm = false }) {
                    Text("取消", color = TextSecondary)
                }
            }
        )
    }
}

@Composable
fun PolicySwitchCard(
    title: String,
    description: String,
    checked: Boolean,
    accent: Color,
    statusText: String,
    onCheckedChange: (Boolean) -> Unit
) {
    Card(
        colors = CardDefaults.cardColors(containerColor = BgCard),
        border = BorderStroke(1.dp, if (checked) accent.copy(alpha = 0.55f) else BorderSubtle),
        shape = RoundedCornerShape(12.dp)
    ) {
        Row(
            modifier = Modifier
                .fillMaxWidth()
                .padding(14.dp),
            verticalAlignment = Alignment.CenterVertically
        ) {
            Column(modifier = Modifier.weight(1f).padding(end = 12.dp)) {
                Text(title, color = TextPrimary, fontWeight = FontWeight.SemiBold, fontSize = 14.sp)
                Spacer(Modifier.height(3.dp))
                Text(description, color = TextSecondary, fontSize = 11.5.sp, lineHeight = 16.sp)
                Spacer(Modifier.height(4.dp))
                Text(
                    statusText,
                    color = if (checked) accent else TextMuted,
                    fontSize = 11.sp,
                    fontWeight = FontWeight.SemiBold
                )
            }
            Switch(
                checked = checked,
                onCheckedChange = onCheckedChange,
                colors = SwitchDefaults.colors(
                    checkedThumbColor = Color(0xFF071018),
                    checkedTrackColor = accent,
                    uncheckedThumbColor = TextSecondary,
                    uncheckedTrackColor = BgInput
                )
            )
        }
    }
}

@Composable
fun StatusPill(text: String, color: Color) {
    Surface(
        color = color.copy(alpha = 0.16f),
        border = BorderStroke(1.dp, color.copy(alpha = 0.5f)),
        shape = RoundedCornerShape(6.dp)
    ) {
        Text(
            text = text,
            color = color,
            fontSize = 11.sp,
            fontWeight = FontWeight.SemiBold,
            modifier = Modifier.padding(horizontal = 8.dp, vertical = 3.dp)
        )
    }
}
