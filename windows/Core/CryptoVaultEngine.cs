using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Security.Cryptography;
using System.Text;

namespace ZeroBox.Core
{
    [DataContract]
    public class VaultItemMeta
    {
        [DataMember]
        public string Id { get; set; }

        [DataMember]
        public string Name { get; set; }

        [DataMember]
        public string ItemType { get; set; } // "NOTE" or "FILE"

        [DataMember]
        public long OriginalSize { get; set; }

        [DataMember]
        public string CreatedAt { get; set; }

        [DataMember]
        public string BlobFileName { get; set; }

        public string SizeDisplay
        {
            get
            {
                if (ItemType == "NOTE") return "私密笔记";
                if (OriginalSize < 1024) return OriginalSize + " B";
                if (OriginalSize < 1024 * 1024) return string.Format("{0:F1} KB", OriginalSize / 1024.0);
                return string.Format("{0:F2} MB", OriginalSize / (1024.0 * 1024.0));
            }
        }
    }

    [DataContract]
    internal class VaultIndexDocument
    {
        [DataMember]
        public List<VaultItemMeta> Items { get; set; }

        public VaultIndexDocument()
        {
            Items = new List<VaultItemMeta>();
        }
    }

    /// <summary>
    /// Authenticated Encryption Vault (AES-256-CBC + HMAC-SHA256 Encrypt-then-MAC, PBKDF2-SHA256 100k rounds)
    /// + 3-Pass Cryptographic File & Directory Shredder + Independent Burn-After-Reading support.
    /// Binary Format (ZBX1):
    ///   [4B Magic "ZBX1"][16B Salt][16B IV][N bytes Ciphertext][32B HMAC-SHA256 over Magic+Salt+IV+Ciphertext]
    /// </summary>
    public class CryptoVaultEngine
    {
        private static readonly byte[] MagicHeader = Encoding.ASCII.GetBytes("ZBX1");
        private const int SaltSize = 16;
        private const int IvSize = 16;
        private const int MacSize = 32;
        private const int Pbkdf2Iterations = 100000;

        private readonly string _vaultRoot;
        private readonly string _blobsDir;
        private readonly string _indexFile;
        private readonly string _verifyFile;

        private string _activePassphrase;
        private VaultIndexDocument _index;

        public bool IsUnlocked
        {
            get { return !string.IsNullOrEmpty(_activePassphrase); }
        }

        public bool IsInitialized
        {
            get { return File.Exists(_verifyFile); }
        }

        public CryptoVaultEngine(string vaultRoot)
        {
            _vaultRoot = vaultRoot;
            _blobsDir = Path.Combine(vaultRoot, "blobs");
            _indexFile = Path.Combine(vaultRoot, "vault_index.zbx");
            _verifyFile = Path.Combine(vaultRoot, "vault_canary.zbx");
            _index = new VaultIndexDocument();

            if (!Directory.Exists(_vaultRoot)) Directory.CreateDirectory(_vaultRoot);
            if (!Directory.Exists(_blobsDir)) Directory.CreateDirectory(_blobsDir);
        }

        public bool UnlockOrInitialize(string passphrase)
        {
            if (string.IsNullOrEmpty(passphrase) || passphrase.Length < 4)
            {
                return false;
            }

            if (!IsInitialized)
            {
                byte[] canary = EncryptBytes(Encoding.UTF8.GetBytes("ZEROBOX_VAULT_OK_V1"), passphrase);
                File.WriteAllBytes(_verifyFile, canary);
                _activePassphrase = passphrase;
                _index = new VaultIndexDocument();
                SaveIndex();
                return true;
            }

            try
            {
                byte[] canaryBlob = File.ReadAllBytes(_verifyFile);
                byte[] plain = DecryptBytes(canaryBlob, passphrase);
                string marker = Encoding.UTF8.GetString(plain);
                if (marker != "ZEROBOX_VAULT_OK_V1") return false;

                _activePassphrase = passphrase;
                LoadIndex();
                return true;
            }
            catch
            {
                return false;
            }
        }

        public void Lock()
        {
            _activePassphrase = null;
            _index = new VaultIndexDocument();
        }

        public List<VaultItemMeta> ListItems()
        {
            if (!IsUnlocked) return new List<VaultItemMeta>();
            return new List<VaultItemMeta>(_index.Items);
        }

        public VaultItemMeta AddEncryptedNote(string title, string plainContent)
        {
            EnsureUnlocked();
            string id = Guid.NewGuid().ToString("N").Substring(0, 10).ToUpperInvariant();
            string blobName = id + ".zbx";
            byte[] plainBytes = Encoding.UTF8.GetBytes(plainContent ?? string.Empty);
            byte[] encrypted = EncryptBytes(plainBytes, _activePassphrase);

            File.WriteAllBytes(Path.Combine(_blobsDir, blobName), encrypted);

            VaultItemMeta meta = new VaultItemMeta();
            meta.Id = id;
            meta.Name = string.IsNullOrWhiteSpace(title) ? ("私密笔记_" + id) : title.Trim();
            meta.ItemType = "NOTE";
            meta.OriginalSize = plainBytes.Length;
            meta.CreatedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
            meta.BlobFileName = blobName;

            _index.Items.Insert(0, meta);
            SaveIndex();
            return meta;
        }

        public VaultItemMeta ImportEncryptedFile(string sourceFilePath, bool shredOriginal)
        {
            EnsureUnlocked();
            if (!File.Exists(sourceFilePath))
            {
                throw new FileNotFoundException("Source file not found.", sourceFilePath);
            }

            byte[] plainBytes = File.ReadAllBytes(sourceFilePath);
            byte[] encrypted = EncryptBytes(plainBytes, _activePassphrase);

            string id = Guid.NewGuid().ToString("N").Substring(0, 10).ToUpperInvariant();
            string blobName = id + ".zbx";
            File.WriteAllBytes(Path.Combine(_blobsDir, blobName), encrypted);

            VaultItemMeta meta = new VaultItemMeta();
            meta.Id = id;
            meta.Name = Path.GetFileName(sourceFilePath);
            meta.ItemType = "FILE";
            meta.OriginalSize = plainBytes.Length;
            meta.CreatedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
            meta.BlobFileName = blobName;

            _index.Items.Insert(0, meta);
            SaveIndex();

            if (shredOriginal)
            {
                SecureShredFile(sourceFilePath);
            }

            return meta;
        }

        public byte[] ReadVaultItemBytes(string itemId, bool burnAfterReading)
        {
            EnsureUnlocked();
            VaultItemMeta meta = FindMeta(itemId);
            if (meta == null) throw new FileNotFoundException("Vault item not found: " + itemId);

            string blobPath = Path.Combine(_blobsDir, meta.BlobFileName);
            byte[] cipherBlob = File.ReadAllBytes(blobPath);
            byte[] plain = DecryptBytes(cipherBlob, _activePassphrase);

            if (burnAfterReading)
            {
                DeleteAndShredItem(itemId);
            }

            return plain;
        }

        public string ReadEncryptedNote(string itemId, bool burnAfterReading)
        {
            byte[] plain = ReadVaultItemBytes(itemId, burnAfterReading);
            return Encoding.UTF8.GetString(plain);
        }

        public void DeleteAndShredItem(string itemId)
        {
            EnsureUnlocked();
            VaultItemMeta meta = FindMeta(itemId);
            if (meta == null) return;

            string blobPath = Path.Combine(_blobsDir, meta.BlobFileName);
            SecureShredFile(blobPath);
            _index.Items.Remove(meta);
            SaveIndex();
        }

        public void NukeEntireVault()
        {
            Lock();
            SecureShredDirectory(_vaultRoot);
            Directory.CreateDirectory(_vaultRoot);
            Directory.CreateDirectory(_blobsDir);
        }

        private VaultItemMeta FindMeta(string itemId)
        {
            for (int i = 0; i < _index.Items.Count; i++)
            {
                if (_index.Items[i].Id == itemId) return _index.Items[i];
            }
            return null;
        }

        private void EnsureUnlocked()
        {
            if (!IsUnlocked) throw new InvalidOperationException("Vault is locked. Please unlock with passphrase first.");
        }

        private void LoadIndex()
        {
            if (!File.Exists(_indexFile))
            {
                _index = new VaultIndexDocument();
                return;
            }
            byte[] cipher = File.ReadAllBytes(_indexFile);
            byte[] plain = DecryptBytes(cipher, _activePassphrase);
            using (MemoryStream ms = new MemoryStream(plain))
            {
                DataContractJsonSerializer ser = new DataContractJsonSerializer(typeof(VaultIndexDocument));
                _index = (VaultIndexDocument)ser.ReadObject(ms) ?? new VaultIndexDocument();
            }
        }

        private void SaveIndex()
        {
            using (MemoryStream ms = new MemoryStream())
            {
                DataContractJsonSerializer ser = new DataContractJsonSerializer(typeof(VaultIndexDocument));
                ser.WriteObject(ms, _index);
                byte[] encrypted = EncryptBytes(ms.ToArray(), _activePassphrase);
                File.WriteAllBytes(_indexFile, encrypted);
            }
        }

        public static byte[] EncryptBytes(byte[] plaintext, string passphrase)
        {
            byte[] salt = new byte[SaltSize];
            byte[] iv = new byte[IvSize];
            using (RNGCryptoServiceProvider rng = new RNGCryptoServiceProvider())
            {
                rng.GetBytes(salt);
                rng.GetBytes(iv);
            }

            byte[] encKey;
            byte[] macKey;
            DeriveKeys(passphrase, salt, out encKey, out macKey);

            byte[] ciphertext;
            using (Aes aes = Aes.Create())
            {
                aes.KeySize = 256;
                aes.BlockSize = 128;
                aes.Mode = CipherMode.CBC;
                aes.Padding = PaddingMode.PKCS7;
                aes.Key = encKey;
                aes.IV = iv;

                using (MemoryStream ms = new MemoryStream())
                {
                    using (CryptoStream cs = new CryptoStream(ms, aes.CreateEncryptor(), CryptoStreamMode.Write))
                    {
                        cs.Write(plaintext, 0, plaintext.Length);
                        cs.FlushFinalBlock();
                    }
                    ciphertext = ms.ToArray();
                }
            }

            byte[] payload = new byte[MagicHeader.Length + SaltSize + IvSize + ciphertext.Length];
            Buffer.BlockCopy(MagicHeader, 0, payload, 0, MagicHeader.Length);
            Buffer.BlockCopy(salt, 0, payload, MagicHeader.Length, SaltSize);
            Buffer.BlockCopy(iv, 0, payload, MagicHeader.Length + SaltSize, IvSize);
            Buffer.BlockCopy(ciphertext, 0, payload, MagicHeader.Length + SaltSize + IvSize, ciphertext.Length);

            byte[] mac;
            using (HMACSHA256 hmac = new HMACSHA256(macKey))
            {
                mac = hmac.ComputeHash(payload);
            }

            byte[] finalBlob = new byte[payload.Length + MacSize];
            Buffer.BlockCopy(payload, 0, finalBlob, 0, payload.Length);
            Buffer.BlockCopy(mac, 0, finalBlob, payload.Length, MacSize);
            return finalBlob;
        }

        public static byte[] DecryptBytes(byte[] blob, string passphrase)
        {
            int minLen = MagicHeader.Length + SaltSize + IvSize + MacSize + 16;
            if (blob == null || blob.Length < minLen)
            {
                throw new CryptographicException("Invalid or corrupted ZeroBox vault blob.");
            }

            for (int i = 0; i < MagicHeader.Length; i++)
            {
                if (blob[i] != MagicHeader[i])
                    throw new CryptographicException("Invalid ZeroBox magic header.");
            }

            int payloadLen = blob.Length - MacSize;
            byte[] payload = new byte[payloadLen];
            byte[] storedMac = new byte[MacSize];
            Buffer.BlockCopy(blob, 0, payload, 0, payloadLen);
            Buffer.BlockCopy(blob, payloadLen, storedMac, 0, MacSize);

            byte[] salt = new byte[SaltSize];
            byte[] iv = new byte[IvSize];
            Buffer.BlockCopy(payload, MagicHeader.Length, salt, 0, SaltSize);
            Buffer.BlockCopy(payload, MagicHeader.Length + SaltSize, iv, 0, IvSize);

            byte[] encKey;
            byte[] macKey;
            DeriveKeys(passphrase, salt, out encKey, out macKey);

            byte[] computedMac;
            using (HMACSHA256 hmac = new HMACSHA256(macKey))
            {
                computedMac = hmac.ComputeHash(payload);
            }

            if (!FixedTimeEquals(storedMac, computedMac))
            {
                throw new CryptographicException("Authentication failed: wrong passphrase or tampered vault data.");
            }

            int cipherOffset = MagicHeader.Length + SaltSize + IvSize;
            int cipherLen = payloadLen - cipherOffset;

            using (Aes aes = Aes.Create())
            {
                aes.KeySize = 256;
                aes.BlockSize = 128;
                aes.Mode = CipherMode.CBC;
                aes.Padding = PaddingMode.PKCS7;
                aes.Key = encKey;
                aes.IV = iv;

                using (MemoryStream ms = new MemoryStream())
                {
                    using (CryptoStream cs = new CryptoStream(ms, aes.CreateDecryptor(), CryptoStreamMode.Write))
                    {
                        cs.Write(payload, cipherOffset, cipherLen);
                        cs.FlushFinalBlock();
                    }
                    return ms.ToArray();
                }
            }
        }

        private static void DeriveKeys(string passphrase, byte[] salt, out byte[] encKey, out byte[] macKey)
        {
            using (Rfc2898DeriveBytes kdf = new Rfc2898DeriveBytes(passphrase, salt, Pbkdf2Iterations))
            {
                encKey = kdf.GetBytes(32); // 256-bit AES key
                macKey = kdf.GetBytes(32); // 256-bit HMAC key
            }
        }

        private static bool FixedTimeEquals(byte[] a, byte[] b)
        {
            if (a == null || b == null || a.Length != b.Length) return false;
            int diff = 0;
            for (int i = 0; i < a.Length; i++)
            {
                diff |= a[i] ^ b[i];
            }
            return diff == 0;
        }

        /// <summary>
        /// 3-Pass Cryptographic File Shredder (Random -> 0xFF -> 0x00 -> Truncate -> Rename -> Delete).
        /// </summary>
        public static void SecureShredFile(string filePath)
        {
            if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath)) return;
            try
            {
                File.SetAttributes(filePath, FileAttributes.Normal);
                long length = new FileInfo(filePath).Length;
                if (length > 0)
                {
                    byte[] buffer = new byte[Math.Min(65536, Math.Max(4096, (int)Math.Min(length, 65536)))];
                    using (RNGCryptoServiceProvider rng = new RNGCryptoServiceProvider())
                    using (FileStream fs = new FileStream(filePath, FileMode.Open, FileAccess.Write, FileShare.None))
                    {
                        // Pass 1: Cryptographic random
                        OverwriteStream(fs, length, buffer, rng, false, 0);
                        // Pass 2: 0xFF
                        OverwriteStream(fs, length, buffer, null, true, 0xFF);
                        // Pass 3: 0x00
                        OverwriteStream(fs, length, buffer, null, true, 0x00);
                        fs.SetLength(0);
                        fs.Flush(true);
                    }
                }

                string dir = Path.GetDirectoryName(filePath);
                string randomName = Path.Combine(dir ?? string.Empty, Guid.NewGuid().ToString("N") + ".tmp");
                try
                {
                    File.Move(filePath, randomName);
                    File.Delete(randomName);
                }
                catch
                {
                    File.Delete(filePath);
                }
            }
            catch
            {
                try { File.Delete(filePath); } catch { }
            }
        }

        private static void OverwriteStream(FileStream fs, long length, byte[] buffer, RNGCryptoServiceProvider rng, bool fillByte, byte value)
        {
            fs.Position = 0;
            if (fillByte)
            {
                for (int i = 0; i < buffer.Length; i++) buffer[i] = value;
            }
            long remaining = length;
            while (remaining > 0)
            {
                int chunk = (int)Math.Min(buffer.Length, remaining);
                if (!fillByte && rng != null) rng.GetBytes(buffer);
                fs.Write(buffer, 0, chunk);
                remaining -= chunk;
            }
            fs.Flush(true);
        }

        public static void SecureShredDirectory(string dirPath)
        {
            if (string.IsNullOrWhiteSpace(dirPath) || !Directory.Exists(dirPath)) return;
            try
            {
                string[] files = Directory.GetFiles(dirPath, "*", SearchOption.AllDirectories);
                for (int i = 0; i < files.Length; i++)
                {
                    SecureShredFile(files[i]);
                }
                Directory.Delete(dirPath, true);
            }
            catch
            {
                try { Directory.Delete(dirPath, true); } catch { }
            }
        }
    }
}
