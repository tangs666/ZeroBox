package com.zerobox.sandbox.core

import android.app.admin.DeviceAdminReceiver
import android.app.admin.DevicePolicyManager
import android.content.ComponentName
import android.content.Context
import android.content.Intent
import android.os.UserManager
import android.widget.Toast

/**
 * Profile Owner DeviceAdminReceiver for ZeroBox Android.
 * Inspired by open-source PeterCxy/Shelter and Oasis Feng's Insular.
 * Creates an OS-enforced Linux UID / SELinux isolated Android Work Profile with ZERO Root.
 */
class ZeroBoxDeviceAdminReceiver : DeviceAdminReceiver() {

    override fun onProfileProvisioningComplete(context: Context, intent: Intent) {
        super.onProfileProvisioningComplete(context, intent)
        val dpm = context.getSystemService(Context.DEVICE_POLICY_SERVICE) as DevicePolicyManager
        val admin = getComponentName(context)

        try {
            dpm.setProfileName(admin, "ZeroBox 零界沙盒")
            // Default hardened boundary: block cross-profile clipboard leakage
            dpm.addUserRestriction(admin, UserManager.DISALLOW_CROSS_PROFILE_COPY_PASTE)
            dpm.setProfileEnabled(admin)
        } catch (e: Exception) {
            Toast.makeText(context, "ZeroBox 沙盒初始化异常: ${e.message}", Toast.LENGTH_LONG).show()
        }
    }

    companion object {
        fun getComponentName(context: Context): ComponentName {
            return ComponentName(context.applicationContext, ZeroBoxDeviceAdminReceiver::class.java)
        }
    }
}
