package com.zerobox.sandbox.core

import android.app.Activity
import android.app.admin.DevicePolicyManager
import android.content.Context
import android.content.Intent
import android.os.Build
import android.os.Bundle
import android.os.UserManager

/**
 * Mandatory Android 12+ (API 31+) Provisioning Handler: ACTION_ADMIN_POLICY_COMPLIANCE.
 * Finalizes the newly created ZeroBox Work Profile, applies default clipboard/cross-profile
 * isolation policies, enables the profile, and returns RESULT_OK so Android completes setup cleanly.
 */
class AdminPolicyComplianceActivity : Activity() {
    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        try {
            val dpm = getSystemService(Context.DEVICE_POLICY_SERVICE) as DevicePolicyManager
            val admin = ZeroBoxDeviceAdminReceiver.getComponentName(this)
            if (dpm.isProfileOwnerApp(packageName)) {
                dpm.setProfileName(admin, "ZeroBox 零界沙盒")
                dpm.addUserRestriction(admin, UserManager.DISALLOW_CROSS_PROFILE_COPY_PASTE)
                if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.P) {
                    dpm.addUserRestriction(admin, UserManager.DISALLOW_SHARE_INTO_MANAGED_PROFILE)
                }
                dpm.setProfileEnabled(admin)
            }
        } catch (_: Exception) {
            // Non-fatal: still return RESULT_OK so profile creation is not rolled back
        }

        setResult(RESULT_OK, Intent())
        finish()
    }
}
