package com.zerobox.sandbox.ui

import android.annotation.SuppressLint
import android.webkit.CookieManager
import android.webkit.WebResourceRequest
import android.webkit.WebResourceResponse
import android.webkit.WebSettings
import android.webkit.WebStorage
import android.webkit.WebView
import android.webkit.WebViewClient
import androidx.compose.foundation.BorderStroke
import androidx.compose.foundation.background
import androidx.compose.foundation.layout.*
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.material3.*
import androidx.compose.runtime.*
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import androidx.compose.ui.viewinterop.AndroidView
import com.zerobox.sandbox.model.SandboxPolicy
import com.zerobox.sandbox.ui.theme.*
import java.io.ByteArrayInputStream

@SuppressLint("SetJavaScriptEnabled")
@Composable
fun BrowserScreen(
    policy: SandboxPolicy,
    onWipeBrowserNow: () -> Unit
) {
    var urlInput by remember { mutableStateOf("https://cn.bing.com") }
    var activeUrl by remember { mutableStateOf("https://cn.bing.com") }
    var webViewRef by remember { mutableStateOf<WebView?>(null) }

    Column(
        modifier = Modifier
            .fillMaxSize()
            .background(BgBase)
            .padding(12.dp)
    ) {
        // Policy banner
        Surface(
            color = BgCard,
            border = BorderStroke(1.dp, BorderSubtle),
            shape = RoundedCornerShape(10.dp),
            modifier = Modifier.fillMaxWidth()
        ) {
            Row(
                modifier = Modifier.padding(horizontal = 12.dp, vertical = 8.dp),
                horizontalArrangement = Arrangement.SpaceBetween,
                verticalAlignment = Alignment.CenterVertically
            ) {
                Text(
                    text = "断网:${if (policy.networkAirGap) "ON" else "OFF"} · 退出清空:${if (policy.wipeOnExit) "ON" else "OFF"}",
                    color = if (policy.networkAirGap) AccentCyan else TextSecondary,
                    fontSize = 11.5.sp,
                    fontWeight = FontWeight.SemiBold
                )
                TextButton(
                    onClick = {
                        wipeWebViewState(webViewRef)
                        onWipeBrowserNow()
                    },
                    contentPadding = PaddingValues(horizontal = 8.dp, vertical = 0.dp)
                ) {
                    Text("立即清痕", color = AccentCrimson, fontSize = 12.sp, fontWeight = FontWeight.Bold)
                }
            }
        }

        Spacer(Modifier.height(8.dp))

        // URL Bar
        Row(verticalAlignment = Alignment.CenterVertically, horizontalArrangement = Arrangement.spacedBy(8.dp)) {
            OutlinedTextField(
                value = urlInput,
                onValueChange = { urlInput = it },
                singleLine = true,
                modifier = Modifier.weight(1f),
                colors = OutlinedTextFieldDefaults.colors(
                    focusedBorderColor = AccentCyan,
                    unfocusedBorderColor = BorderSubtle,
                    focusedTextColor = TextPrimary,
                    unfocusedTextColor = TextPrimary,
                    focusedContainerColor = BgInput,
                    unfocusedContainerColor = BgInput
                ),
                placeholder = { Text("输入安全访问网址", color = TextMuted) }
            )
            Button(
                onClick = {
                    val target = urlInput.trim().let {
                        if (it.startsWith("http://") || it.startsWith("https://") || it == "about:blank") it
                        else "https://$it"
                    }
                    activeUrl = target
                    webViewRef?.loadUrl(target)
                },
                colors = ButtonDefaults.buttonColors(containerColor = AccentCyan, contentColor = Color(0xFF071018)),
                shape = RoundedCornerShape(8.dp)
            ) {
                Text("访问", fontWeight = FontWeight.Bold)
            }
        }

        Spacer(Modifier.height(8.dp))

        // Isolated WebView Container
        AndroidView(
            modifier = Modifier
                .fillMaxSize()
                .background(Color.White, RoundedCornerShape(10.dp)),
            factory = { ctx ->
                WebView(ctx).apply {
                    webViewRef = this
                    settings.javaScriptEnabled = policy.browserJavaScriptEnabled
                    settings.domStorageEnabled = !policy.wipeOnExit
                    settings.cacheMode = WebSettings.LOAD_NO_CACHE
                    settings.allowFileAccess = false
                    settings.allowContentAccess = false
                    settings.setGeolocationEnabled(false)
                    settings.saveFormData = false
                    @Suppress("DEPRECATION")
                    settings.savePassword = false

                    webViewClient = object : WebViewClient() {
                        override fun shouldInterceptRequest(
                            view: WebView?,
                            request: WebResourceRequest?
                        ): WebResourceResponse? {
                            if (policy.networkAirGap) {
                                val blockedHtml = "<html><body style='background:#0B0F19;color:#00E5FF;font-family:sans-serif;padding:24px;'>" +
                                    "<h3>ZeroBox 物理断网隔离 (Air-Gap) 已拦截连接</h3>" +
                                    "<p style='color:#94A3B8;'>当前处于物理断网模式，如需浏览外部网页请前往首页关闭【物理断网隔离】独立开关。</p></body></html>"
                                return WebResourceResponse(
                                    "text/html",
                                    "UTF-8",
                                    ByteArrayInputStream(blockedHtml.toByteArray(Charsets.UTF_8))
                                )
                            }
                            return super.shouldInterceptRequest(view, request)
                        }
                    }
                    loadUrl(activeUrl)
                }
            },
            update = { webView ->
                webView.settings.javaScriptEnabled = policy.browserJavaScriptEnabled
            }
        )
    }
}

fun wipeWebViewState(webView: WebView?) {
    try {
        webView?.stopLoading()
        webView?.loadUrl("about:blank")
        webView?.clearHistory()
        webView?.clearCache(true)
        webView?.clearFormData()
        CookieManager.getInstance().removeAllCookies(null)
        CookieManager.getInstance().flush()
        WebStorage.getInstance().deleteAllData()
    } catch (_: Exception) { }
}
