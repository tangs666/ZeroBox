package com.zerobox.sandbox.model

/**
 * Unified cross-platform security policy model aligned 1:1 with ZeroBox Windows (shared/policy_schema.json).
 * Every single destructive or isolation switch is INDEPENDENT and never locked on.
 */
data class SandboxPolicy(
    val burnAfterReading: Boolean = false,
    val wipeOnExit: Boolean = true,
    val networkAirGap: Boolean = false,
    val clipboardIsolation: Boolean = true,
    val antiCapture: Boolean = true,
    val autoFreezeOnExit: Boolean = false,
    val browserJavaScriptEnabled: Boolean = true
)

data class SandboxAppInfo(
    val packageName: String,
    val label: String,
    val isHiddenOrFrozen: Boolean,
    val isSuspended: Boolean,
    val isSystemApp: Boolean
)

data class VaultItemMeta(
    val id: String,
    val name: String,
    val itemType: String, // "NOTE" or "FILE"
    val originalSize: Long,
    val createdAt: String,
    val blobFileName: String
)

data class AuditLogEntry(
    val timestamp: String,
    val level: String,
    val source: String,
    val message: String
)
