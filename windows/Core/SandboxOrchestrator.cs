using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using ZeroBox.Models;

namespace ZeroBox.Core
{
    /// <summary>
    /// Central Sandbox Orchestrator v2.0.
    /// Supports custom drive selection (auto-defaults to D:\ZeroBox when D: exists!),
    /// full Sandboxie-Plus virtual disk / .exe & .msi installer workspace,
    /// crash-free isolated browser, AppContainer, Windows Sandbox (.wsb), and AES-256 Vault.
    /// </summary>
    public class SandboxOrchestrator
    {
        private static readonly string RootPointerFile = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "ZeroBox_StorageRoot.txt");

        public string DataRoot { get; private set; }
        public string SandboxesRoot { get; private set; }
        public string BoxesRoot { get; private set; }
        public string BrowserSessionsRoot { get; private set; }
        public string VaultRoot { get; private set; }
        public string TempViewRoot { get; private set; }
        public string PolicyFilePath { get; private set; }

        public SandboxPolicy Policy { get; private set; }
        public AppContainerEngine AppContainer { get; private set; }
        public WindowsSandboxEngine WindowsSandbox { get; private set; }
        public SandboxieEngine Sandboxie { get; private set; }
        public BrowserSandboxEngine BrowserSandbox { get; private set; }
        public CryptoVaultEngine Vault { get; private set; }

        public List<SandboxSession> Sessions { get; private set; }
        public List<AuditEntry> AuditLogs { get; private set; }

        public event Action<AuditEntry> AuditLogged;

        public SandboxOrchestrator(string customRoot)
        {
            Sessions = new List<SandboxSession>();
            AuditLogs = new List<AuditEntry>();

            AppContainer = new AppContainerEngine();
            WindowsSandbox = new WindowsSandboxEngine();
            Sandboxie = new SandboxieEngine();
            BrowserSandbox = new BrowserSandboxEngine();

            string resolvedRoot = !string.IsNullOrWhiteSpace(customRoot)
                ? customRoot
                : ResolveDefaultOrSavedRoot();

            InitializeRoot(resolvedRoot, string.IsNullOrWhiteSpace(customRoot));

            // If Sandboxie-Plus is installed, sync active box to the selected drive immediately!
            if (Sandboxie.IsAvailable())
            {
                Sandboxie.SyncBoxConfiguration(
                    Policy.ActiveBoxName,
                    SandboxesRoot,
                    Policy,
                    delegate(string lvl, string msg) { Log(lvl, "SANDBOXIE", msg); });
            }
        }

        private static string ResolveDefaultOrSavedRoot()
        {
            try
            {
                if (File.Exists(RootPointerFile))
                {
                    string saved = File.ReadAllText(RootPointerFile, Encoding.UTF8).Trim();
                    if (!string.IsNullOrEmpty(saved))
                    {
                        string rootDrive = Path.GetPathRoot(saved);
                        if (!string.IsNullOrEmpty(rootDrive) && Directory.Exists(rootDrive))
                            return saved;
                    }
                }
            }
            catch { }

            // Auto-prefer D:\ZeroBox (or first writable non-C fixed drive) so we NEVER bloat C: drive by default!
            try
            {
                DriveInfo[] drives = DriveInfo.GetDrives();
                for (int i = 0; i < drives.Length; i++)
                {
                    if (drives[i].IsReady &&
                        drives[i].DriveType == DriveType.Fixed &&
                        !drives[i].Name.StartsWith("C:", StringComparison.OrdinalIgnoreCase))
                    {
                        string candidate = Path.Combine(drives[i].Name, "ZeroBox");
                        if (CanWriteToDirectory(candidate))
                            return candidate;
                    }
                }
            }
            catch { }

            string cCandidate = @"C:\ZeroBox";
            if (CanWriteToDirectory(cCandidate)) return cCandidate;

            string localCandidate = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "ZeroBox");
            if (CanWriteToDirectory(localCandidate)) return localCandidate;

            return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "ZeroBox_Data");
        }

        private static bool CanWriteToDirectory(string dirPath)
        {
            try
            {
                if (!Directory.Exists(dirPath)) Directory.CreateDirectory(dirPath);
                string probe = Path.Combine(dirPath, ".zb_write_probe");
                File.WriteAllText(probe, "ok");
                File.Delete(probe);
                return true;
            }
            catch
            {
                return false;
            }
        }

        private void InitializeRoot(string rootPath, bool persistPointer)
        {
            DataRoot = rootPath;
            SandboxesRoot = Path.Combine(DataRoot, "Sandboxes");
            BoxesRoot = Path.Combine(DataRoot, "AppContainers");
            BrowserSessionsRoot = Path.Combine(DataRoot, "BrowserSessions");
            VaultRoot = Path.Combine(DataRoot, "Vault");
            TempViewRoot = Path.Combine(DataRoot, "TempView");
            PolicyFilePath = Path.Combine(DataRoot, "policy.json");

            EnsureDirectories();

            if (persistPointer)
            {
                try
                {
                    string ptrDir = Path.GetDirectoryName(RootPointerFile);
                    if (!string.IsNullOrEmpty(ptrDir) && !Directory.Exists(ptrDir))
                        Directory.CreateDirectory(ptrDir);
                    File.WriteAllText(RootPointerFile, DataRoot, Encoding.UTF8);
                }
                catch { }
            }

            Policy = SandboxPolicy.Load(PolicyFilePath);
            Vault = new CryptoVaultEngine(VaultRoot);

            Log("INFO", "STORAGE", "ZeroBox 沙盒磁盘根目录已就绪: " + DataRoot);
        }

        public void ChangeStorageRoot(string newRootPath)
        {
            if (string.IsNullOrWhiteSpace(newRootPath)) return;
            SandboxPolicy oldPolicy = Policy;
            InitializeRoot(newRootPath.Trim(), true);
            Policy = oldPolicy;
            SavePolicy();

            Log("OK", "STORAGE", "已切换沙盒存储磁盘/根目录至: " + DataRoot);
        }

        /// <summary>
        /// Creates a root directory (like D:\ZeroBox) using one-time UAC elevation and grants the
        /// current Windows user full control so Windows 11 restricted drive roots never block switching!
        /// </summary>
        public bool TryCreateDirectoryElevated(string targetDir)
        {
            try
            {
                string safePath = targetDir.Replace("'", "''");
                string user = Environment.UserName.Replace("'", "''");
                // Use PowerShell instead of cmd.exe to avoid cmd.exe multi-quote stripping bugs
                // and grant both current user and BUILTIN\Users (*S-1-5-32-545) FullControl on this folder.
                string psScript = string.Format(
                    "New-Item -ItemType Directory -Path '{0}' -Force | Out-Null; " +
                    "& icacls '{0}' /grant '{1}:(OI)(CI)F' /grant '*S-1-5-32-545:(OI)(CI)F' /T /C /Q",
                    safePath, user);

                string encoded = Convert.ToBase64String(Encoding.Unicode.GetBytes(psScript));

                ProcessStartInfo psi = new ProcessStartInfo();
                psi.FileName = "powershell.exe";
                psi.Arguments = "-NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -EncodedCommand " + encoded;
                psi.Verb = "runas";
                psi.UseShellExecute = true;
                psi.WindowStyle = ProcessWindowStyle.Hidden;

                using (Process p = Process.Start(psi))
                {
                    if (p != null) p.WaitForExit(15000);
                }

                return CanWriteToDirectory(targetDir);
            }
            catch
            {
                return false;
            }
        }

        public List<DriveInfo> GetFixedDrives()
        {
            List<DriveInfo> list = new List<DriveInfo>();
            try
            {
                DriveInfo[] drives = DriveInfo.GetDrives();
                for (int i = 0; i < drives.Length; i++)
                {
                    if (drives[i].IsReady && drives[i].DriveType == DriveType.Fixed)
                        list.Add(drives[i]);
                }
            }
            catch { }
            return list;
        }

        public string GetCurrentDriveFreeText()
        {
            try
            {
                string root = Path.GetPathRoot(DataRoot);
                DriveInfo di = new DriveInfo(root);
                if (di.IsReady)
                {
                    return string.Format("{0} (可用 {1:F1} GB)", DataRoot, di.AvailableFreeSpace / (1024.0 * 1024.0 * 1024.0));
                }
            }
            catch { }
            return DataRoot;
        }

        private void EnsureDirectories()
        {
            string[] dirs = new string[] { DataRoot, SandboxesRoot, BoxesRoot, BrowserSessionsRoot, VaultRoot, TempViewRoot };
            for (int i = 0; i < dirs.Length; i++)
            {
                if (!Directory.Exists(dirs[i])) Directory.CreateDirectory(dirs[i]);
            }
        }

        public void SavePolicy()
        {
            Policy.Save(PolicyFilePath);
            if (Sandboxie.IsAvailable())
            {
                Sandboxie.SyncBoxConfiguration(
                    Policy.ActiveBoxName,
                    SandboxesRoot,
                    Policy,
                    delegate(string lvl, string msg) { Log(lvl, "SANDBOXIE", msg); });
            }
        }

        public void Log(string level, string source, string message)
        {
            AuditEntry entry = new AuditEntry(level, source, message);
            AuditLogs.Insert(0, entry);
            if (AuditLogs.Count > 300) AuditLogs.RemoveAt(AuditLogs.Count - 1);
            Action<AuditEntry> handler = AuditLogged;
            if (handler != null) handler(entry);
        }

        public SandboxSession LaunchApplication(string targetPath, string arguments)
        {
            SandboxEngineType engine = Policy.GetEngineType();

            // Auto-smart routing: if user chose SandboxiePlus (default) and it's installed, use it!
            // If SandboxiePlus is not installed and it's a normal .exe, inform cleanly or allow AppContainer.
            if (engine == SandboxEngineType.SandboxiePlus)
            {
                SandboxSession s = Sandboxie.LaunchInSandboxie(
                    targetPath,
                    arguments,
                    SandboxesRoot,
                    Policy.ActiveBoxName,
                    Policy,
                    delegate(string lvl, string msg) { Log(lvl, "SANDBOXIE", msg); });
                Sessions.Insert(0, s);
                return s;
            }

            string boxDir = Policy.WipeOnExit
                ? Path.Combine(BoxesRoot, "Box_" + DateTime.Now.ToString("HHmmss") + "_" + Guid.NewGuid().ToString("N").Substring(0, 6))
                : Path.Combine(BoxesRoot, "PersistentBox");

            SandboxSession session;
            if (engine == SandboxEngineType.WindowsSandbox)
            {
                session = WindowsSandbox.LaunchInWindowsSandbox(
                    targetPath,
                    boxDir,
                    Policy,
                    delegate(string lvl, string msg) { Log(lvl, "WSB", msg); });
            }
            else
            {
                session = AppContainer.LaunchInAppContainer(
                    targetPath,
                    arguments,
                    boxDir,
                    Policy,
                    delegate(string lvl, string msg) { Log(lvl, "APPCONTAINER", msg); });
            }

            Sessions.Insert(0, session);
            return session;
        }

        public SandboxSession LaunchBrowser(string url)
        {
            SandboxSession session = BrowserSandbox.LaunchIsolatedBrowser(
                url,
                BrowserSessionsRoot,
                SandboxesRoot,
                Policy,
                Sandboxie,
                delegate(string lvl, string msg) { Log(lvl, "BROWSER", msg); });
            Sessions.Insert(0, session);
            return session;
        }

        public List<InstalledSandboxApp> ScanInstalledApps()
        {
            return Sandboxie.ScanInstalledSandboxApps(SandboxesRoot, Policy.ActiveBoxName);
        }

        public void RefreshSessions()
        {
            for (int i = 0; i < Sessions.Count; i++)
            {
                SandboxSession s = Sessions[i];
                if (s.Status == "已销毁" || s.Status == "已终止") continue;

                // Browser and Sandboxie Start.exe launchers spawn child processes and exit their bootstrapper PID:
                // NEVER prematurely mark them dead or wipe their profile while user is actively using them!
                if (s.IsBrowserSession || s.EngineType == SandboxEngineType.SandboxiePlus)
                {
                    continue;
                }

                if (s.ProcessId <= 0) continue;

                try
                {
                    using (Process p = Process.GetProcessById(s.ProcessId))
                    {
                        if (p.HasExited)
                        {
                            s.Status = "已退出";
                            s.MemoryText = "0 MB";
                            if (Policy.WipeOnExit)
                            {
                                CleanupSessionResources(s, true);
                                s.Status = "已自动清空";
                            }
                        }
                        else
                        {
                            s.Status = "隔离运行中";
                            s.MemoryText = string.Format("{0:F1} MB", p.WorkingSet64 / (1024.0 * 1024.0));
                        }
                    }
                }
                catch
                {
                    s.Status = "已退出";
                    s.MemoryText = "0 MB";
                }
            }
        }

        public void TerminateSession(SandboxSession session, bool forceWipe)
        {
            if (session == null) return;
            bool shouldWipe = forceWipe || Policy.WipeOnExit;

            if (session.JobHandle != IntPtr.Zero)
            {
                Win32Native.TerminateJobObject(session.JobHandle, 1);
                Win32Native.CloseHandle(session.JobHandle);
                session.JobHandle = IntPtr.Zero;
            }

            if (session.ProcessId > 0)
            {
                try
                {
                    using (Process p = Process.GetProcessById(session.ProcessId))
                    {
                        if (!p.HasExited) p.Kill();
                    }
                }
                catch { }
            }

            if (session.EngineType == SandboxEngineType.SandboxiePlus && !string.IsNullOrEmpty(session.SandboxieBoxName))
            {
                Sandboxie.TerminateAndWipeBox(
                    session.SandboxieBoxName,
                    shouldWipe,
                    delegate(string lvl, string msg) { Log(lvl, "SANDBOXIE", msg); });
            }

            CleanupSessionResources(session, shouldWipe);
            session.Status = shouldWipe ? "已销毁" : "已终止";
            session.MemoryText = "0 MB";
            Log("WARN", "ORCHESTRATOR", string.Format("会话 {0} ({1}) 已终止 | 清空数据={2}",
                session.SessionId, session.DisplayName, shouldWipe));
        }

        private void CleanupSessionResources(SandboxSession session, bool wipeFiles)
        {
            if (session.JobHandle != IntPtr.Zero)
            {
                Win32Native.CloseHandle(session.JobHandle);
                session.JobHandle = IntPtr.Zero;
            }

            if (wipeFiles)
            {
                if (!string.IsNullOrEmpty(session.ContainerProfileName))
                {
                    AppContainerEngine.DeleteProfileSafe(session.ContainerProfileName);
                    session.ContainerProfileName = string.Empty;
                }
                if (session.EngineType != SandboxEngineType.SandboxiePlus &&
                    !string.IsNullOrEmpty(session.WorkspaceDir) &&
                    Directory.Exists(session.WorkspaceDir))
                {
                    CryptoVaultEngine.SecureShredDirectory(session.WorkspaceDir);
                }
            }
        }

        public void HandleApplicationExit()
        {
            Policy.Save(PolicyFilePath);
            CryptoVaultEngine.SecureShredDirectory(TempViewRoot);

            for (int i = 0; i < Sessions.Count; i++)
            {
                if (Policy.WipeOnExit)
                {
                    TerminateSession(Sessions[i], true);
                }
                else
                {
                    if (Sessions[i].JobHandle != IntPtr.Zero)
                    {
                        Win32Native.CloseHandle(Sessions[i].JobHandle);
                        Sessions[i].JobHandle = IntPtr.Zero;
                    }
                }
            }

            if (Policy.WipeOnExit)
            {
                if (Sandboxie.IsAvailable())
                {
                    Sandboxie.TerminateAndWipeBox(
                        Policy.ActiveBoxName,
                        true,
                        delegate(string lvl, string msg) { Log(lvl, "SANDBOXIE", msg); });
                }
                CryptoVaultEngine.SecureShredDirectory(BoxesRoot);
                CryptoVaultEngine.SecureShredDirectory(BrowserSessionsRoot);
            }
        }

        public void PanicNukeAll(bool includeEncryptedVault)
        {
            for (int i = 0; i < Sessions.Count; i++)
            {
                TerminateSession(Sessions[i], true);
            }
            Sessions.Clear();

            if (Sandboxie.IsAvailable())
            {
                Sandboxie.TerminateAndWipeBox(
                    Policy.ActiveBoxName,
                    true,
                    delegate(string lvl, string msg) { Log(lvl, "SANDBOXIE", msg); });
            }

            CryptoVaultEngine.SecureShredDirectory(BoxesRoot);
            CryptoVaultEngine.SecureShredDirectory(BrowserSessionsRoot);
            CryptoVaultEngine.SecureShredDirectory(TempViewRoot);

            if (includeEncryptedVault)
            {
                Vault.NukeEntireVault();
            }

            EnsureDirectories();
            Log("ALERT", "PANIC", "核爆销毁完成：所有沙盒进程、虚拟磁盘、浏览器痕迹与临时文件已彻底清除！");
        }
    }
}
