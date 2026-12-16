package com.zerobox.sandbox.core

import android.app.Notification
import android.app.NotificationChannel
import android.app.NotificationManager
import android.content.Context
import android.content.Intent
import android.content.pm.ServiceInfo
import android.net.VpnService
import android.os.Build
import android.os.ParcelFileDescriptor
import java.io.FileInputStream
import java.util.concurrent.atomic.AtomicBoolean

/**
 * No-Root Local Loopback VPN Air-Gap Firewall Service (inspired by NetGuard / RethinkDNS).
 * When enabled inside the Work Profile (or standalone), captures all IPv4/IPv6 routes into a
 * local blackhole TUN interface and silently drops all outbound packets — achieving true
 * packet-level network air-gapping without requiring Root!
 */
class ZeroBoxAirGapVpnService : VpnService() {

    private var vpnInterface: ParcelFileDescriptor? = null
    private var drainThread: Thread? = null

    override fun onStartCommand(intent: Intent?, flags: Int, startId: Int): Int {
        if (intent?.action == ACTION_STOP) {
            stopAirGap()
            stopSelf()
            return START_NOT_STICKY
        }

        startForegroundNotification()
        startAirGapSinkhole()
        return START_STICKY
    }

    private fun startForegroundNotification() {
        val channelId = "zerobox_airgap_channel"
        val nm = getSystemService(Context.NOTIFICATION_SERVICE) as NotificationManager
        if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.O) {
            val channel = NotificationChannel(
                channelId,
                "ZeroBox 物理断网防火墙",
                NotificationManager.IMPORTANCE_LOW
            )
            nm.createNotificationChannel(channel)
        }
        val builder = if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.O) {
            Notification.Builder(this, channelId)
        } else {
            @Suppress("DEPRECATION")
            Notification.Builder(this)
        }
        val notification = builder
            .setContentTitle("ZeroBox 物理断网隔离 (Air-Gap) 已激活")
            .setContentText("所有沙盒出站网络数据包正在本地黑洞丢弃，零流量外泄")
            .setSmallIcon(android.R.drawable.ic_lock_lock)
            .setOngoing(true)
            .build()

        if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.UPSIDE_DOWN_CAKE) {
            startForeground(
                NOTIFICATION_ID,
                notification,
                ServiceInfo.FOREGROUND_SERVICE_TYPE_SPECIAL_USE
            )
        } else {
            startForeground(NOTIFICATION_ID, notification)
        }
    }

    private fun startAirGapSinkhole() {
        stopAirGap()
        try {
            val builder = Builder()
                .setSession("ZeroBox Air-Gap Sinkhole")
                .addAddress("10.255.255.1", 32)
                .addRoute("0.0.0.0", 0)
                .addAddress("fd00:zer0::1".replace("zer0", "7000"), 128)
                .addRoute("::", 0)
                .setBlocking(true)

            vpnInterface = builder.establish()
            isRunning.set(vpnInterface != null)

            // Drain & drop all outbound packets silently in background thread
            val pfd = vpnInterface ?: return
            drainThread = Thread {
                val buffer = ByteArray(32767)
                try {
                    FileInputStream(pfd.fileDescriptor).use { input ->
                        while (isRunning.get() && !Thread.currentThread().isInterrupted) {
                            val read = input.read(buffer)
                            if (read < 0) break
                            // Packet intentionally dropped (Air-Gap blackhole)
                        }
                    }
                } catch (_: Exception) {
                    // Normal shutdown on interface close
                }
            }.apply {
                name = "ZeroBox-AirGap-Sinkhole"
                isDaemon = true
                start()
            }
        } catch (_: Exception) {
            isRunning.set(false)
        }
    }

    private fun stopAirGap() {
        isRunning.set(false)
        drainThread?.interrupt()
        drainThread = null
        try {
            vpnInterface?.close()
        } catch (_: Exception) { }
        vpnInterface = null
    }

    override fun onDestroy() {
        stopAirGap()
        super.onDestroy()
    }

    companion object {
        const val ACTION_START = "com.zerobox.sandbox.AIRGAP_START"
        const val ACTION_STOP = "com.zerobox.sandbox.AIRGAP_STOP"
        private const val NOTIFICATION_ID = 9001
        val isRunning = AtomicBoolean(false)
    }
}
