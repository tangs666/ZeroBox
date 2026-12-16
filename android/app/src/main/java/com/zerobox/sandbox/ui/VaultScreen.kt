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
import androidx.compose.ui.text.input.PasswordVisualTransformation
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import com.zerobox.sandbox.core.CryptoVaultManager
import com.zerobox.sandbox.model.SandboxPolicy
import com.zerobox.sandbox.model.VaultItemMeta
import com.zerobox.sandbox.ui.theme.*

@Composable
fun VaultScreen(
    vault: CryptoVaultManager,
    policy: SandboxPolicy,
    onImportFileClick: () -> Unit,
    vaultRefreshSignal: Int
) {
    var unlocked by remember { mutableStateOf(vault.isUnlocked) }
    var passphrase by remember { mutableStateOf("") }
    var errorMsg by remember { mutableStateOf<String?>(null) }
    var items by remember { mutableStateOf(vault.listItems()) }

    var noteTitle by remember { mutableStateOf("") }
    var noteBody by remember { mutableStateOf("") }

    var viewerTitle by remember { mutableStateOf<String?>(null) }
    var viewerContent by remember { mutableStateOf<String?>(null) }
    var pendingBurnMeta by remember { mutableStateOf<VaultItemMeta?>(null) }

    LaunchedEffect(vaultRefreshSignal, unlocked) {
        items = if (unlocked) vault.listItems() else emptyList()
    }

    LazyColumn(
        modifier = Modifier
            .fillMaxSize()
            .background(BgBase)
            .padding(16.dp),
        verticalArrangement = Arrangement.spacedBy(12.dp)
    ) {
        item {
            Card(
                colors = CardDefaults.cardColors(containerColor = BgCard),
                border = BorderStroke(1.dp, if (unlocked) AccentEmerald else AccentAmber),
                shape = RoundedCornerShape(12.dp)
            ) {
                Column(modifier = Modifier.padding(14.dp)) {
                    Text(
                        "AES-256-GCM 加密保险箱",
                        color = TextPrimary,
                        fontWeight = FontWeight.Bold,
                        fontSize = 15.sp
                    )
                    Spacer(Modifier.height(4.dp))
                    Text(
                        text = if (unlocked)
                            "已解锁 · PBKDF2-SHA256 (10万轮) + AES-256-GCM 认证加密 | 当前阅后即焚: ${if (policy.burnAfterReading) "ON" else "OFF"}"
                        else if (vault.isInitialized)
                            "保险箱已锁定，请输入主密码解锁"
                        else
                            "首次使用：请设置保险箱主密码（至少 4 位字符）",
                        color = if (unlocked) AccentEmerald else AccentAmber,
                        fontSize = 12.sp
                    )

                    if (!unlocked) {
                        Spacer(Modifier.height(10.dp))
                        OutlinedTextField(
                            value = passphrase,
                            onValueChange = { passphrase = it; errorMsg = null },
                            visualTransformation = PasswordVisualTransformation(),
                            singleLine = true,
                            label = { Text("主密码") },
                            modifier = Modifier.fillMaxWidth()
                        )
                        errorMsg?.let {
                            Spacer(Modifier.height(4.dp))
                            Text(it, color = AccentCrimson, fontSize = 12.sp)
                        }
                        Spacer(Modifier.height(10.dp))
                        Button(
                            onClick = {
                                if (vault.unlockOrInitialize(passphrase)) {
                                    passphrase = ""
                                    unlocked = true
                                    items = vault.listItems()
                                } else {
                                    errorMsg = "主密码错误或长度不足 4 位"
                                }
                            },
                            colors = ButtonDefaults.buttonColors(containerColor = AccentCyan, contentColor = Color(0xFF071018)),
                            modifier = Modifier.fillMaxWidth()
                        ) { Text("解锁 / 初始化保险箱", fontWeight = FontWeight.Bold) }
                    } else {
                        Spacer(Modifier.height(10.dp))
                        Row(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
                            Button(
                                onClick = onImportFileClick,
                                colors = ButtonDefaults.buttonColors(containerColor = AccentPurple),
                                modifier = Modifier.weight(1f)
                            ) { Text("加密导入文件", fontSize = 12.5.sp) }

                            OutlinedButton(
                                onClick = {
                                    vault.lock()
                                    unlocked = false
                                    items = emptyList()
                                },
                                border = BorderStroke(1.dp, AccentAmber),
                                modifier = Modifier.weight(1f)
                            ) { Text("立即上锁", color = AccentAmber, fontSize = 12.5.sp) }
                        }
                    }
                }
            }
        }

        if (unlocked) {
            item {
                Card(
                    colors = CardDefaults.cardColors(containerColor = BgCard),
                    border = BorderStroke(1.dp, BorderSubtle),
                    shape = RoundedCornerShape(12.dp)
                ) {
                    Column(modifier = Modifier.padding(14.dp)) {
                        Text("新建 AES-256 加密私密笔记", color = AccentCyan, fontWeight = FontWeight.Bold, fontSize = 13.5.sp)
                        Spacer(Modifier.height(8.dp))
                        OutlinedTextField(
                            value = noteTitle,
                            onValueChange = { noteTitle = it },
                            singleLine = true,
                            label = { Text("笔记标题") },
                            modifier = Modifier.fillMaxWidth()
                        )
                        Spacer(Modifier.height(8.dp))
                        OutlinedTextField(
                            value = noteBody,
                            onValueChange = { noteBody = it },
                            label = { Text("私密内容（落盘全程密文）") },
                            minLines = 3,
                            modifier = Modifier.fillMaxWidth()
                        )
                        Spacer(Modifier.height(8.dp))
                        Button(
                            onClick = {
                                if (noteBody.isNotBlank()) {
                                    vault.addEncryptedNote(noteTitle, noteBody)
                                    noteTitle = ""
                                    noteBody = ""
                                    items = vault.listItems()
                                }
                            },
                            colors = ButtonDefaults.buttonColors(containerColor = AccentEmerald, contentColor = Color(0xFF071018)),
                            modifier = Modifier.fillMaxWidth()
                        ) { Text("加密存入保险箱", fontWeight = FontWeight.Bold) }
                    }
                }
            }

            item {
                Text("已加密条目 (${items.size})", color = TextSecondary, fontSize = 12.5.sp)
            }

            items(items, key = { it.id }) { item ->
                Card(
                    colors = CardDefaults.cardColors(containerColor = BgCard),
                    border = BorderStroke(1.dp, BorderSubtle),
                    shape = RoundedCornerShape(10.dp)
                ) {
                    Row(
                        modifier = Modifier
                            .fillMaxWidth()
                            .padding(12.dp),
                        verticalAlignment = Alignment.CenterVertically
                    ) {
                        Column(modifier = Modifier.weight(1f)) {
                            Text("[${item.itemType}] ${item.name}", color = TextPrimary, fontWeight = FontWeight.SemiBold, fontSize = 13.5.sp)
                            Text("${item.originalSize} B · ${item.createdAt}", color = TextMuted, fontSize = 11.sp)
                        }
                        Row(horizontalArrangement = Arrangement.spacedBy(6.dp)) {
                            OutlinedButton(
                                onClick = {
                                    if (policy.burnAfterReading) {
                                        pendingBurnMeta = item
                                    } else {
                                        val bytes = vault.readItemBytes(item.id, false)
                                        viewerTitle = item.name
                                        viewerContent = if (item.itemType == "NOTE")
                                            String(bytes, Charsets.UTF_8)
                                        else
                                            "文件已解密验证通过（${bytes.size} 字节）。为防泄露未落盘明文。"
                                    }
                                },
                                border = BorderStroke(1.dp, AccentCyan),
                                contentPadding = PaddingValues(horizontal = 10.dp, vertical = 4.dp)
                            ) { Text("查看", color = AccentCyan, fontSize = 12.sp) }

                            OutlinedButton(
                                onClick = {
                                    vault.deleteAndShredItem(item.id)
                                    items = vault.listItems()
                                },
                                border = BorderStroke(1.dp, AccentCrimson),
                                contentPadding = PaddingValues(horizontal = 10.dp, vertical = 4.dp)
                            ) { Text("粉碎", color = AccentCrimson, fontSize = 12.sp) }
                        }
                    }
                }
            }
        }
    }

    pendingBurnMeta?.let { target ->
        AlertDialog(
            onDismissRequest = { pendingBurnMeta = null },
            containerColor = BgCard,
            title = { Text("阅后即焚警告", color = AccentAmber, fontWeight = FontWeight.Bold) },
            text = {
                Text(
                    "【阅后即焚】开关当前处于开启状态！打开「${target.name}」后将立即对其密文执行 3-Pass 彻底粉碎销毁，不可恢复。是否继续？",
                    color = TextSecondary
                )
            },
            confirmButton = {
                Button(
                    onClick = {
                        val bytes = vault.readItemBytes(target.id, true)
                        pendingBurnMeta = null
                        items = vault.listItems()
                        viewerTitle = "${target.name} [已焚毁]"
                        viewerContent = if (target.itemType == "NOTE")
                            String(bytes, Charsets.UTF_8)
                        else
                            "文件已完成一次性解密（${bytes.size} 字节），原保险箱密文已 3-Pass 彻底焚毁！"
                    },
                    colors = ButtonDefaults.buttonColors(containerColor = AccentAmber, contentColor = Color(0xFF071018))
                ) { Text("确认查看并焚毁") }
            },
            dismissButton = {
                TextButton(onClick = { pendingBurnMeta = null }) { Text("取消", color = TextSecondary) }
            }
        )
    }

    if (viewerTitle != null && viewerContent != null) {
        AlertDialog(
            onDismissRequest = { viewerTitle = null; viewerContent = null },
            containerColor = BgCard,
            title = { Text(viewerTitle!!, color = AccentCyan, fontWeight = FontWeight.Bold) },
            text = { Text(viewerContent!!, color = TextPrimary) },
            confirmButton = {
                Button(onClick = { viewerTitle = null; viewerContent = null }) { Text("关闭") }
            }
        )
    }
}
