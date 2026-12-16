package com.zerobox.sandbox.core

import android.app.Activity
import android.app.admin.DevicePolicyManager
import android.content.Intent
import android.os.Build
import android.os.Bundle

/**
 * Mandatory Android 12+ (API 31+) Provisioning Handler: ACTION_GET_PROVISIONING_MODE.
 * Tells Android ManagedProvisioning that ZeroBox requests a Personal-Owned Managed (Work) Profile.
 * Without this Activity, Android 12/13/14/15/16 aborts with "无法设置设备 / 请与您的 IT 管理员联系".
 */
class GetProvisioningModeActivity : Activity() {
    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        val result = Intent().apply {
            if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.Q) {
                putExtra(
                    DevicePolicyManager.EXTRA_PROVISIONING_MODE,
                    DevicePolicyManager.PROVISIONING_MODE_MANAGED_PROFILE
                )
            }
        }
        setResult(RESULT_OK, result)
        finish()
    }
}
