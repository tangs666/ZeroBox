package com.zerobox.sandbox.data

import android.content.Context
import android.content.SharedPreferences
import com.zerobox.sandbox.model.SandboxPolicy

class PolicyRepository(context: Context) {
    private val prefs: SharedPreferences =
        context.getSharedPreferences("zerobox_policy_prefs", Context.MODE_PRIVATE)

    fun loadPolicy(): SandboxPolicy {
        return SandboxPolicy(
            burnAfterReading = prefs.getBoolean("burn_after_reading", false),
            wipeOnExit = prefs.getBoolean("wipe_on_exit", false),
            networkAirGap = prefs.getBoolean("network_air_gap", false),
            clipboardIsolation = prefs.getBoolean("clipboard_isolation", true),
            antiCapture = prefs.getBoolean("anti_capture", true),
            autoFreezeOnExit = prefs.getBoolean("auto_freeze_on_exit", false),
            browserJavaScriptEnabled = prefs.getBoolean("browser_js", true)
        )
    }

    fun savePolicy(policy: SandboxPolicy) {
        prefs.edit()
            .putBoolean("burn_after_reading", policy.burnAfterReading)
            .putBoolean("wipe_on_exit", policy.wipeOnExit)
            .putBoolean("network_air_gap", policy.networkAirGap)
            .putBoolean("clipboard_isolation", policy.clipboardIsolation)
            .putBoolean("anti_capture", policy.antiCapture)
            .putBoolean("auto_freeze_on_exit", policy.autoFreezeOnExit)
            .putBoolean("browser_js", policy.browserJavaScriptEnabled)
            .apply()
    }
}
