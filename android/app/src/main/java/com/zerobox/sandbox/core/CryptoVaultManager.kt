package com.zerobox.sandbox.core

import android.content.Context
import android.os.Build
import com.zerobox.sandbox.model.VaultItemMeta
import org.json.JSONArray
import org.json.JSONObject
import java.io.File
import java.io.RandomAccessFile
import java.security.SecureRandom
import java.text.SimpleDateFormat
import java.util.Date
import java.util.Locale
import java.util.UUID
import javax.crypto.Cipher
import javax.crypto.SecretKeyFactory
import javax.crypto.spec.GCMParameterSpec
import javax.crypto.spec.PBEKeySpec
import javax.crypto.spec.SecretKeySpec

/**
 * Authenticated AES-256-GCM Encrypted Vault + 3-Pass Cryptographic Shredder (API 21 -> API 35).
 * Uses PBKDF2WithHmacSHA256 on Android 8+ (API 26+) and automatic PBKDF2WithHmacSHA1 fallback
 * on older Android 5.0-7.1 (API 21-25), tagged cleanly in the blob magic header (ZBA2 vs ZBA1).
 */
class CryptoVaultManager(context: Context) {

    private val vaultRoot = File(context.filesDir, "zerobox_vault").apply { mkdirs() }
    private val blobsDir = File(vaultRoot, "blobs").apply { mkdirs() }
    private val canaryFile = File(vaultRoot, "vault_canary.zba")
    private val indexFile = File(vaultRoot, "vault_index.zba")

    private var activePassphrase: String? = null
    private val items = mutableListOf<VaultItemMeta>()

    val isInitialized: Boolean
        get() = canaryFile.exists()

    val isUnlocked: Boolean
        get() = !activePassphrase.isNullOrEmpty()

    fun unlockOrInitialize(passphrase: String): Boolean {
        if (passphrase.length < 4) return false
        return if (!isInitialized) {
            val canary = encryptBytes("ZEROBOX_ANDROID_VAULT_V2".toByteArray(Charsets.UTF_8), passphrase)
            canaryFile.writeBytes(canary)
            activePassphrase = passphrase
            items.clear()
            saveIndex()
            true
        } else {
            try {
                val plain = decryptBytes(canaryFile.readBytes(), passphrase)
                val marker = String(plain, Charsets.UTF_8)
                if (marker != "ZEROBOX_ANDROID_VAULT_V2" && marker != "ZEROBOX_ANDROID_VAULT_V1") return false
                activePassphrase = passphrase
                loadIndex()
                true
            } catch (_: Exception) {
                false
            }
        }
    }

    fun lock() {
        activePassphrase = null
        items.clear()
    }

    fun listItems(): List<VaultItemMeta> {
        if (!isUnlocked) return emptyList()
        return items.toList()
    }

    fun addEncryptedNote(title: String, plainContent: String): VaultItemMeta {
        val pass = activePassphrase ?: error("Vault is locked")
        val id = UUID.randomUUID().toString().replace("-", "").take(10).uppercase(Locale.US)
        val blobName = "$id.zba"
        val plainBytes = plainContent.toByteArray(Charsets.UTF_8)
        val encrypted = encryptBytes(plainBytes, pass)
        File(blobsDir, blobName).writeBytes(encrypted)

        val meta = VaultItemMeta(
            id = id,
            name = title.trim().ifEmpty { "私密笔记_$id" },
            itemType = "NOTE",
            originalSize = plainBytes.size.toLong(),
            createdAt = SimpleDateFormat("yyyy-MM-dd HH:mm:ss", Locale.US).format(Date()),
            blobFileName = blobName
        )
        items.add(0, meta)
        saveIndex()
        return meta
    }

    fun addEncryptedFileBytes(fileName: String, plainBytes: ByteArray): VaultItemMeta {
        val pass = activePassphrase ?: error("Vault is locked")
        val id = UUID.randomUUID().toString().replace("-", "").take(10).uppercase(Locale.US)
        val blobName = "$id.zba"
        val encrypted = encryptBytes(plainBytes, pass)
        File(blobsDir, blobName).writeBytes(encrypted)

        val meta = VaultItemMeta(
            id = id,
            name = fileName.ifEmpty { "加密文件_$id" },
            itemType = "FILE",
            originalSize = plainBytes.size.toLong(),
            createdAt = SimpleDateFormat("yyyy-MM-dd HH:mm:ss", Locale.US).format(Date()),
            blobFileName = blobName
        )
        items.add(0, meta)
        saveIndex()
        return meta
    }

    fun readItemBytes(itemId: String, burnAfterReading: Boolean): ByteArray {
        val pass = activePassphrase ?: error("Vault is locked")
        val meta = items.firstOrNull { it.id == itemId } ?: error("Vault item not found")
        val blob = File(blobsDir, meta.blobFileName)
        val plain = decryptBytes(blob.readBytes(), pass)
        if (burnAfterReading) {
            deleteAndShredItem(itemId)
        }
        return plain
    }

    fun deleteAndShredItem(itemId: String) {
        val meta = items.firstOrNull { it.id == itemId } ?: return
        secureShredFile(File(blobsDir, meta.blobFileName))
        items.remove(meta)
        saveIndex()
    }

    fun nukeAllVaultData() {
        lock()
        secureShredDirectory(vaultRoot)
        vaultRoot.mkdirs()
        blobsDir.mkdirs()
    }

    private fun saveIndex() {
        val pass = activePassphrase ?: return
        val arr = JSONArray()
        items.forEach { item ->
            arr.put(JSONObject().apply {
                put("id", item.id)
                put("name", item.name)
                put("itemType", item.itemType)
                put("originalSize", item.originalSize)
                put("createdAt", item.createdAt)
                put("blobFileName", item.blobFileName)
            })
        }
        indexFile.writeBytes(encryptBytes(arr.toString().toByteArray(Charsets.UTF_8), pass))
    }

    private fun loadIndex() {
        items.clear()
        val pass = activePassphrase ?: return
        if (!indexFile.exists()) return
        val plain = decryptBytes(indexFile.readBytes(), pass)
        val arr = JSONArray(String(plain, Charsets.UTF_8))
        for (i in 0 until arr.length()) {
            val o = arr.getJSONObject(i)
            items.add(
                VaultItemMeta(
                    id = o.getString("id"),
                    name = o.getString("name"),
                    itemType = o.getString("itemType"),
                    originalSize = o.getLong("originalSize"),
                    createdAt = o.getString("createdAt"),
                    blobFileName = o.getString("blobFileName")
                )
            )
        }
    }

    companion object {
        private val MAGIC_SHA256 = "ZBA2".toByteArray(Charsets.US_ASCII)
        private val MAGIC_SHA1 = "ZBA1".toByteArray(Charsets.US_ASCII)
        private const val SALT_SIZE = 16
        private const val NONCE_SIZE = 12
        private const val TAG_BITS = 128
        private const val PBKDF2_ITERS = 65_000

        private fun deriveKey(passphrase: String, salt: ByteArray, useSha256: Boolean): SecretKeySpec {
            val algo = if (useSha256) "PBKDF2WithHmacSHA256" else "PBKDF2WithHmacSHA1"
            val factory = SecretKeyFactory.getInstance(algo)
            val spec = PBEKeySpec(passphrase.toCharArray(), salt, PBKDF2_ITERS, 256)
            val keyBytes = factory.generateSecret(spec).encoded
            return SecretKeySpec(keyBytes, "AES")
        }

        fun encryptBytes(plaintext: ByteArray, passphrase: String): ByteArray {
            val useSha256 = Build.VERSION.SDK_INT >= Build.VERSION_CODES.O
            val magic = if (useSha256) MAGIC_SHA256 else MAGIC_SHA1
            val rng = SecureRandom()
            val salt = ByteArray(SALT_SIZE).also { rng.nextBytes(it) }
            val nonce = ByteArray(NONCE_SIZE).also { rng.nextBytes(it) }
            val key = deriveKey(passphrase, salt, useSha256)

            val cipher = Cipher.getInstance("AES/GCM/NoPadding")
            cipher.init(Cipher.ENCRYPT_MODE, key, GCMParameterSpec(TAG_BITS, nonce))
            val ciphertext = cipher.doFinal(plaintext)

            return magic + salt + nonce + ciphertext
        }

        fun decryptBytes(blob: ByteArray, passphrase: String): ByteArray {
            val headerSize = 4 + SALT_SIZE + NONCE_SIZE
            require(blob.size > headerSize + 16) { "Corrupted ZeroBox blob" }
            val magicStr = String(blob.copyOfRange(0, 4), Charsets.US_ASCII)
            val useSha256 = when (magicStr) {
                "ZBA2" -> true
                "ZBA1" -> false
                else -> error("Invalid ZeroBox magic header")
            }
            val salt = blob.copyOfRange(4, 4 + SALT_SIZE)
            val nonce = blob.copyOfRange(4 + SALT_SIZE, headerSize)
            val ciphertext = blob.copyOfRange(headerSize, blob.size)
            val key = deriveKey(passphrase, salt, useSha256)

            val cipher = Cipher.getInstance("AES/GCM/NoPadding")
            cipher.init(Cipher.DECRYPT_MODE, key, GCMParameterSpec(TAG_BITS, nonce))
            return cipher.doFinal(ciphertext)
        }

        fun secureShredFile(file: File) {
            if (!file.exists() || !file.isFile) return
            try {
                val len = file.length()
                if (len > 0) {
                    val rng = SecureRandom()
                    val buf = ByteArray(minOf(65536L, maxOf(4096L, len)).toInt())
                    RandomAccessFile(file, "rws").use { raf ->
                        overwrite(raf, len, buf) { rng.nextBytes(it) }
                        buf.fill(0xFF.toByte())
                        overwrite(raf, len, buf) { }
                        buf.fill(0x00)
                        overwrite(raf, len, buf) { }
                        raf.setLength(0)
                    }
                }
                val renamed = File(file.parentFile, UUID.randomUUID().toString().replace("-", "") + ".tmp")
                if (file.renameTo(renamed)) {
                    renamed.delete()
                } else {
                    file.delete()
                }
            } catch (_: Exception) {
                file.delete()
            }
        }

        private fun overwrite(raf: RandomAccessFile, length: Long, buf: ByteArray, fillFn: (ByteArray) -> Unit) {
            raf.seek(0)
            var remaining = length
            while (remaining > 0) {
                fillFn(buf)
                val chunk = minOf(buf.size.toLong(), remaining).toInt()
                raf.write(buf, 0, chunk)
                remaining -= chunk
            }
        }

        fun secureShredDirectory(dir: File) {
            if (!dir.exists()) return
            dir.walkBottomUp().forEach { f ->
                if (f.isFile) secureShredFile(f) else f.delete()
            }
        }
    }
}
