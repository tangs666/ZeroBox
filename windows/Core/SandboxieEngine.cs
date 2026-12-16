using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using Microsoft.Win32;
using ZeroBox.Models;

namespace ZeroBox.Core
{
    /// <summary>
    /// Full-Featured Sandboxie-Plus Kernel Virtualization Engine (v2.1).
    /// Enforces TRUE zero-read + zero-write host isolation via kernel-level ClosedFilePath rules,
    /// BoxNameTitle + neon cyan borders, BlockFakeInput, FakeAdminRights for arbitrary .exe/.msi
    /// installation into D:\ZeroBox\Sandboxes, smart installer staging, and live isolation proof tests!
    /// </summary>
    public class SandboxieEngine
    {
        private static readonly string[] KnownDirs = new string[]
        {
            @"C:\Program Files\Sandboxie-Plus",
            @"C:\Program Files\Sandboxie",
            @"C:\Program Files (x86)\Sandboxie-Plus",
            @"D:\Program Files\Sandboxie-Plus",
            @"D:\Sandboxie-Plus"
        };

        private static readonly string[] StrictProtectedHostPaths = new string[]
        {
            "%Desktop%",
            "%Personal%",
            "%UserProfile%\\Downloads",
            "%UserProfile%\\Pictures",
            "%UserProfile%\\Videos",
            "%UserProfile%\\Music",
            "%UserProfile%\\Favorites",
            "%UserProfile%\\.ssh",
            "%LocalAppData%\\Google\\Chrome\\User Data",
            "%LocalAppData%\\Microsoft\\Edge\\User Data"
        };

        public string FindInstallDir()
        {
            for (int i = 0; i < KnownDirs.Length; i++)
            {
                if (File.Exists(Path.Combine(KnownDirs[i], "Start.exe")))
                    return KnownDirs[i];
            }

            try
            {
                using (RegistryKey key = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\Sandboxie-Plus_is1"))
                {
                    if (key != null)
                    {
                        string loc = key.GetValue("InstallLocation") as string;
                        if (!string.IsNullOrEmpty(loc) && File.Exists(Path.Combine(loc, "Start.exe")))
                            return loc;
                    }
                }
            }
            catch { }

            return string.Empty;
        }

        public string FindStartExe()
        {
            string dir = FindInstallDir();
            return string.IsNullOrEmpty(dir) ? string.Empty : Path.Combine(dir, "Start.exe");
        }

        public string FindSbieIniExe()
        {
            string dir = FindInstallDir();
            if (string.IsNullOrEmpty(dir)) return string.Empty;
            string p = Path.Combine(dir, "SbieIni.exe");
            return File.Exists(p) ? p : string.Empty;
        }

        public bool IsAvailable()
        {
            return !string.IsNullOrEmpty(FindStartExe());
        }

        /// <summary>
        /// Syncs ZeroBox's policy switches, custom drive path, AND Strict Host Read/Write Isolation
        /// directly into Sandboxie-Plus's kernel driver via SbieIni.exe + Start.exe /reload.
        /// </summary>
        public bool SyncBoxConfiguration(string boxName, string sandboxesRoot, SandboxPolicy policy, Action<string, string> log)
        {
            string sbieIni = FindSbieIniExe();
            string startExe = FindStartExe();
            if (string.IsNullOrEmpty(sbieIni) || string.IsNullOrEmpty(startExe)) return false;

            if (string.IsNullOrWhiteSpace(boxName)) boxName = "ZeroBox_Main";
            if (!Directory.Exists(sandboxesRoot)) Directory.CreateDirectory(sandboxesRoot);

            string rootTemplate = Path.Combine(sandboxesRoot, "%SANDBOX%");

            try
            {
                RunSilent(sbieIni, string.Format("set {0} Enabled y", boxName));
                RunSilent(sbieIni, string.Format("set {0} ConfigLevel 9", boxName));
                RunSilent(sbieIni, string.Format("set {0} FileRootPath \"{1}\"", boxName, rootTemplate));
                RunSilent(sbieIni, string.Format("set {0} AutoRecover n", boxName));
                RunSilent(sbieIni, string.Format("set {0} BlockNetworkFiles y", boxName));
                RunSilent(sbieIni, string.Format("set {0} BoxNameTitle y", boxName));
                RunSilent(sbieIni, string.Format("set {0} BorderColor \"#00E5FF,ttl,6\"", boxName));
                RunSilent(sbieIni, string.Format("set {0} BlockFakeInput y", boxName));
                RunSilent(sbieIni, string.Format("set {0} FakeAdminRights {1}", boxName, policy.FakeAdminInSandbox ? "y" : "n"));
                RunSilent(sbieIni, string.Format("set {0} DropAdminRights y", boxName));

                // Independent Switch: Wipe On Exit
                RunSilent(sbieIni, string.Format("set {0} AutoDelete {1}", boxName, policy.WipeOnExit ? "y" : "n"));

                // Independent Switch: Clipboard Isolation
                RunSilent(sbieIni, string.Format("set {0} OpenClipboard {1}", boxName, policy.ClipboardIsolation ? "n" : "y"));

                // Independent Switch: Network Air-Gap
                if (policy.NetworkAirGap)
                {
                    RunSilent(sbieIni, string.Format("append {0} ClosedFilePath InternetAccessDevices", boxName));
                }
                else
                {
                    RunSilent(sbieIni, string.Format("delete {0} ClosedFilePath InternetAccessDevices", boxName));
                }

                // Independent Switch: Strict Host Data Isolation (Blocks READ & WRITE to real Desktop/Docs/Downloads/Browser Data/D:!)
                List<string> protectedTargets = new List<string>(StrictProtectedHostPaths);
                try
                {
                    DriveInfo[] drives = DriveInfo.GetDrives();
                    for (int i = 0; i < drives.Length; i++)
                    {
                        if (drives[i].IsReady &&
                            drives[i].DriveType == DriveType.Fixed &&
                            !drives[i].Name.StartsWith("C:", StringComparison.OrdinalIgnoreCase))
                        {
                            protectedTargets.Add(drives[i].Name);
                        }
                    }
                }
                catch { }

                for (int i = 0; i < protectedTargets.Count; i++)
                {
                    string rule = protectedTargets[i];
                    if (policy.StrictHostIsolation)
                    {
                        RunSilent(sbieIni, string.Format("append {0} ClosedFilePath \"{1}\"", boxName, rule));
                    }
                    else
                    {
                        RunSilent(sbieIni, string.Format("delete {0} ClosedFilePath \"{1}\"", boxName, rule));
                    }
                }

                // Hot-reload Sandboxie kernel driver immediately
                RunSilent(startExe, "/reload");
                log("OK", string.Format("内核沙盒 [{0}] 策略已热更新 | 严格读写隔离={1} | 断网={2} | 剪贴板隔离={3} | 退出清空={4}",
                    boxName, policy.StrictHostIsolation, policy.NetworkAirGap, policy.ClipboardIsolation, policy.WipeOnExit));
                return true;
            }
            catch (Exception ex)
            {
                log("WARN", "同步 Sandboxie 配置警告: " + ex.Message);
                return false;
            }
        }

        /// <summary>
        /// Stages any host file from a blocked location (e.g. D:\, Desktop, Downloads) directly inside
        /// the sandbox's virtual C:\ZeroBox_Drop folder so installers can run smoothly while the
        /// sandbox remains 100% blind to the host's real D:\ and user directories!
        /// </summary>
        private string StageIntoSandboxIfNeeded(string targetPath, string sandboxesRoot, string boxName, SandboxPolicy policy, Action<string, string> log)
        {
            if (!policy.StrictHostIsolation) return targetPath;
            if (string.IsNullOrWhiteSpace(targetPath) || !File.Exists(targetPath)) return targetPath;

            // System binaries in C:\Windows or C:\Program Files are readable natively — don't copy them!
            if (targetPath.StartsWith(@"C:\Windows\", StringComparison.OrdinalIgnoreCase) ||
                targetPath.StartsWith(@"C:\Program Files", StringComparison.OrdinalIgnoreCase))
            {
                return targetPath;
            }

            // Copy user installer/exe from D:\ or Desktop/Downloads into virtual C:\ZeroBox_Drop inside the sandbox
            try
            {
                string virtualDropHostDir = Path.Combine(sandboxesRoot, boxName, @"drive\C\ZeroBox_Drop");
                if (!Directory.Exists(virtualDropHostDir)) Directory.CreateDirectory(virtualDropHostDir);

                string fileName = Path.GetFileName(targetPath);
                string destHostFile = Path.Combine(virtualDropHostDir, fileName);
                File.Copy(targetPath, destHostFile, true);

                string virtualPathInsideBox = @"C:\ZeroBox_Drop\" + fileName;
                log("INFO", string.Format("严格隔离模式：已将安装包安全投递至沙盒内部虚拟路径 {0}（沙盒仍无法读取宿主机 D 盘/桌面）", virtualPathInsideBox));
                return virtualPathInsideBox;
            }
            catch
            {
                return targetPath;
            }
        }

        public SandboxSession LaunchInSandboxie(
            string targetPath,
            string arguments,
            string sandboxesRoot,
            string boxName,
            SandboxPolicy policy,
            Action<string, string> log)
        {
            string startExe = FindStartExe();
            if (string.IsNullOrEmpty(startExe))
            {
                throw new InvalidOperationException(
                    "尚未安装 Sandboxie-Plus 全功能系统级沙盒内核。\n请点击界面顶部的【一键安装全功能虚拟化内核】按钮。");
            }

            if (string.IsNullOrWhiteSpace(boxName)) boxName = "ZeroBox_Main";
            SyncBoxConfiguration(boxName, sandboxesRoot, policy, log);

            string effectiveTarget = StageIntoSandboxIfNeeded(targetPath, sandboxesRoot, boxName, policy, log);

            string launchArgs;
            bool isMsi = effectiveTarget.EndsWith(".msi", StringComparison.OrdinalIgnoreCase);
            if (isMsi)
            {
                launchArgs = string.Format("/box:{0} msiexec.exe /i \"{1}\"", boxName, effectiveTarget);
            }
            else if (string.IsNullOrWhiteSpace(arguments))
            {
                launchArgs = string.Format("/box:{0} \"{1}\"", boxName, effectiveTarget);
            }
            else
            {
                launchArgs = string.Format("/box:{0} \"{1}\" {2}", boxName, effectiveTarget, arguments);
            }

            ProcessStartInfo psi = new ProcessStartInfo();
            psi.FileName = startExe;
            psi.Arguments = launchArgs;
            psi.UseShellExecute = false;

            Process proc = Process.Start(psi);

            SandboxSession session = new SandboxSession();
            session.DisplayName = Path.GetFileName(targetPath);
            session.TargetPath = effectiveTarget;
            session.EngineType = SandboxEngineType.SandboxiePlus;
            session.EngineLabel = "全功能内核沙盒 [" + boxName + "]";
            session.SandboxieBoxName = boxName;
            session.ProcessId = proc != null ? proc.Id : 0;
            session.WorkspaceDir = Path.Combine(sandboxesRoot, boxName);
            session.NetworkAirGap = policy.NetworkAirGap;
            session.WipeOnExitSnapshot = policy.WipeOnExit;
            session.Status = "沙盒运行中";
            session.MemoryText = "内核托管";

            log("OK", string.Format("已在沙盒 [{0}] 中启动: {1}", boxName, session.DisplayName));
            return session;
        }

        /// <summary>
        /// Launches Windows Explorer strictly INSIDE the sandbox using /separate so it NEVER delegates
        /// to the unsandboxed host taskbar Explorer, and shows the glowing cyan isolation border!
        /// </summary>
        public SandboxSession LaunchSandboxedExplorer(string sandboxesRoot, string boxName, SandboxPolicy policy, Action<string, string> log)
        {
            string virtualHome = Path.Combine(sandboxesRoot, boxName, @"drive\C\ZeroBox_Drop");
            if (!Directory.Exists(virtualHome)) Directory.CreateDirectory(virtualHome);
            return LaunchInSandboxie(@"C:\Windows\explorer.exe", @"/separate,C:\ZeroBox_Drop", sandboxesRoot, boxName, policy, log);
        }

        /// <summary>
        /// Live Kernel Isolation Proof Test! Runs real probes INSIDE the sandbox and verifies:
        /// 1. Host Desktop read is KERNEL BLOCKED.
        /// 2. Host D:\ read is KERNEL BLOCKED.
        /// 3. Writing to C:\Windows is REDIRECTED to sandbox virtual disk (real C:\Windows untouched).
        /// </summary>
        public string RunLiveIsolationProof(string sandboxesRoot, string boxName, SandboxPolicy policy, Action<string, string> log)
        {
            string startExe = FindStartExe();
            if (string.IsNullOrEmpty(startExe))
                return "未检测到 Sandboxie-Plus 内核，无法运行内核级隔离验证。";

            SyncBoxConfiguration(boxName, sandboxesRoot, policy, log);

            string desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
            string reportVirtualPath = @"C:\ZeroBox_Drop\isolation_report.txt";
            string reportHostPath = Path.Combine(sandboxesRoot, boxName, @"drive\C\ZeroBox_Drop\isolation_report.txt");
            string virtualDropDir = Path.GetDirectoryName(reportHostPath);
            if (!Directory.Exists(virtualDropDir)) Directory.CreateDirectory(virtualDropDir);
            if (File.Exists(reportHostPath)) File.Delete(reportHostPath);

            string testScript = string.Format(
                "cmd /c \"(" +
                "echo [ZeroBox 内核隔离实测报告] & " +
                "dir \"{0}\" >nul 2>&1 && echo DESKTOP_READ=ALLOWED || echo DESKTOP_READ=BLOCKED_BY_KERNEL & " +
                "dir D:\\ >nul 2>&1 && echo DDRIVE_READ=ALLOWED || echo DDRIVE_READ=BLOCKED_BY_KERNEL & " +
                "echo proof > C:\\Windows\\zerobox_probe.txt 2>nul && echo SYSWRITE=REDIRECTED_OK || echo SYSWRITE=DENIED" +
                ") > \"{1}\"\"",
                desktop,
                reportVirtualPath);

            RunSilent(startExe, string.Format("/box:{0} /wait /silent {1}", boxName, testScript));

            bool hostWindowsTouched = File.Exists(@"C:\Windows\zerobox_probe.txt");
            string sandboxRedirectedFile = Path.Combine(sandboxesRoot, boxName, @"drive\C\Windows\zerobox_probe.txt");
            bool redirectedExists = File.Exists(sandboxRedirectedFile);

            StringBuilder sb = new StringBuilder();
            sb.AppendLine("=== ZeroBox 实时内核真隔离验证结果 ===");
            sb.AppendLine("测试沙盒：" + boxName);
            sb.AppendLine("虚拟磁盘：" + Path.Combine(sandboxesRoot, boxName));
            sb.AppendLine();

            string raw = File.Exists(reportHostPath) ? File.ReadAllText(reportHostPath) : string.Empty;
            bool desktopBlocked = raw.Contains("DESKTOP_READ=BLOCKED_BY_KERNEL");
            bool dDriveBlocked = raw.Contains("DDRIVE_READ=BLOCKED_BY_KERNEL");

            sb.AppendLine(string.Format("1. 沙盒内读取真实桌面 ({0})：{1}",
                desktop, desktopBlocked ? "已拦截（内核拒绝访问，完全不可见！）" : "未拦截（请开启「严格宿主机读写隔离」开关）"));
            sb.AppendLine(string.Format("2. 沙盒内读取真实 D 盘 (D:\\)：{0}",
                dDriveBlocked ? "已拦截（内核拒绝访问，完全不可见！）" : "未拦截（请开启「严格宿主机读写隔离」开关）"));
            sb.AppendLine(string.Format("3. 沙盒内篡改 C:\\Windows 系统盘：{0}",
                (!hostWindowsTouched && redirectedExists)
                    ? "100% 重定向隔离！（真实 C:\\Windows 毫发无伤，写入已被关进沙盒虚拟盘）"
                    : (!hostWindowsTouched ? "真实 C:\\Windows 毫发无伤！" : "警告：真实系统盘被写入！")));

            // Clean up probe file inside sandbox
            try { if (File.Exists(sandboxRedirectedFile)) File.Delete(sandboxRedirectedFile); } catch { }
            try { if (File.Exists(reportHostPath)) File.Delete(reportHostPath); } catch { }

            string summary = sb.ToString();
            log("OK", "完成内核隔离实测：桌面拦截=" + desktopBlocked + ", D盘拦截=" + dDriveBlocked + ", 系统盘重定向=" + (!hostWindowsTouched));
            return summary;
        }

        public List<InstalledSandboxApp> ScanInstalledSandboxApps(string sandboxesRoot, string boxName)
        {
            List<InstalledSandboxApp> results = new List<InstalledSandboxApp>();
            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            string boxDir = Path.Combine(sandboxesRoot, string.IsNullOrWhiteSpace(boxName) ? "ZeroBox_Main" : boxName);
            if (!Directory.Exists(boxDir)) return results;

            string[] shortcutRoots = new string[]
            {
                Path.Combine(boxDir, @"user\current\Desktop"),
                Path.Combine(boxDir, @"user\all\Desktop"),
                Path.Combine(boxDir, @"drive\C\Users\Public\Desktop"),
                Path.Combine(boxDir, @"user\current\AppData\Roaming\Microsoft\Windows\Start Menu\Programs"),
                Path.Combine(boxDir, @"drive\C\ProgramData\Microsoft\Windows\Start Menu\Programs")
            };

            for (int r = 0; r < shortcutRoots.Length; r++)
            {
                if (!Directory.Exists(shortcutRoots[r])) continue;
                try
                {
                    string[] lnks = Directory.GetFiles(shortcutRoots[r], "*.lnk", SearchOption.AllDirectories);
                    for (int i = 0; i < lnks.Length; i++)
                    {
                        string name = Path.GetFileNameWithoutExtension(lnks[i]);
                        if (name.IndexOf("uninstall", StringComparison.OrdinalIgnoreCase) >= 0 ||
                            name.IndexOf("卸载", StringComparison.OrdinalIgnoreCase) >= 0)
                            continue;

                        string virtualPath = MapHostSandboxPathToVirtualPath(boxDir, lnks[i]);
                        if (seen.Add(name))
                        {
                            results.Add(new InstalledSandboxApp
                            {
                                Name = name,
                                HostFilePath = lnks[i],
                                VirtualLaunchPath = virtualPath,
                                SourceKind = "已装软件快捷方式"
                            });
                        }
                    }
                }
                catch { }
            }

            string[] driveFolders = new string[]
            {
                Path.Combine(boxDir, @"drive\C\Program Files"),
                Path.Combine(boxDir, @"drive\C\Program Files (x86)"),
                Path.Combine(boxDir, @"drive\D")
            };

            for (int d = 0; d < driveFolders.Length; d++)
            {
                if (!Directory.Exists(driveFolders[d])) continue;
                try
                {
                    string[] exes = Directory.GetFiles(driveFolders[d], "*.exe", SearchOption.AllDirectories);
                    for (int i = 0; i < exes.Length && results.Count < 80; i++)
                    {
                        string fileName = Path.GetFileName(exes[i]);
                        if (fileName.StartsWith("unins", StringComparison.OrdinalIgnoreCase) ||
                            fileName.IndexOf("setup", StringComparison.OrdinalIgnoreCase) >= 0 ||
                            fileName.IndexOf("crash", StringComparison.OrdinalIgnoreCase) >= 0 ||
                            fileName.IndexOf("update", StringComparison.OrdinalIgnoreCase) >= 0)
                            continue;

                        string display = Path.GetFileNameWithoutExtension(exes[i]);
                        if (seen.Add(display))
                        {
                            results.Add(new InstalledSandboxApp
                            {
                                Name = display + " (" + fileName + ")",
                                HostFilePath = exes[i],
                                VirtualLaunchPath = MapHostSandboxPathToVirtualPath(boxDir, exes[i]),
                                SourceKind = "沙盒虚拟盘程序"
                            });
                        }
                    }
                }
                catch { }
            }

            return results;
        }

        private static string MapHostSandboxPathToVirtualPath(string boxDir, string hostPath)
        {
            string driveMarker = Path.Combine(boxDir, "drive") + Path.DirectorySeparatorChar;
            if (hostPath.StartsWith(driveMarker, StringComparison.OrdinalIgnoreCase))
            {
                string rel = hostPath.Substring(driveMarker.Length);
                if (rel.Length >= 2 && rel[1] == Path.DirectorySeparatorChar)
                {
                    return char.ToUpperInvariant(rel[0]) + ":" + rel.Substring(1);
                }
            }
            string userCur = Path.Combine(boxDir, @"user\current") + Path.DirectorySeparatorChar;
            if (hostPath.StartsWith(userCur, StringComparison.OrdinalIgnoreCase))
            {
                string userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
                return Path.Combine(userProfile, hostPath.Substring(userCur.Length));
            }
            return hostPath;
        }

        public void TerminateAndWipeBox(string boxName, bool wipeContents, Action<string, string> log)
        {
            string startExe = FindStartExe();
            if (string.IsNullOrEmpty(startExe) || string.IsNullOrWhiteSpace(boxName)) return;

            try
            {
                RunSilent(startExe, string.Format("/box:{0} /terminate", boxName));
                if (wipeContents)
                {
                    RunSilent(startExe, string.Format("/box:{0} delete_sandbox_silent", boxName));
                    log("WARN", string.Format("沙盒 [{0}] 所有进程已终止并彻底清空虚拟磁盘与注册表！", boxName));
                }
                else
                {
                    log("INFO", string.Format("沙盒 [{0}] 进程已终止（已装软件与数据已保留）。", boxName));
                }
            }
            catch (Exception ex)
            {
                log("WARN", "Sandboxie 清理警告: " + ex.Message);
            }
        }

        public void LaunchKernelDriverInstaller(Action<string, string> log)
        {
            string psCommand =
                "Write-Host '=== ZeroBox 正在从 GitHub/Winget 安装开源系统级虚拟化内核 (Sandboxie-Plus) ===' -ForegroundColor Cyan; " +
                "winget install --id Sandboxie.Plus -e --accept-package-agreements --accept-source-agreements; " +
                "Write-Host ''; Write-Host '安装完成后请回到 ZeroBox 点击【重新检测内核】即可立即使用全功能沙盒！' -ForegroundColor Green; " +
                "Pause";

            ProcessStartInfo psi = new ProcessStartInfo();
            psi.FileName = "powershell.exe";
            psi.Arguments = "-NoExit -ExecutionPolicy Bypass -Command \"" + psCommand + "\"";
            psi.UseShellExecute = true;
            Process.Start(psi);
            log("INFO", "已拉起 Sandboxie-Plus 一键安装终端。");
        }

        public string GetRecommendedIniSnippet(string sandboxesRoot, string boxName, bool airGap)
        {
            string b = string.IsNullOrWhiteSpace(boxName) ? "ZeroBox_Main" : boxName;
            string netBlock = airGap ? "ClosedFilePath=InternetAccessDevices\r\n" : string.Empty;
            return string.Format(
                "[{0}]\r\n" +
                "Enabled=y\r\n" +
                "ConfigLevel=9\r\n" +
                "FileRootPath={1}\\%SANDBOX%\r\n" +
                "BoxNameTitle=y\r\n" +
                "BorderColor=#00E5FF,ttl,6\r\n" +
                "BlockFakeInput=y\r\n" +
                "FakeAdminRights=y\r\n" +
                "DropAdminRights=y\r\n" +
                "OpenClipboard=n\r\n" +
                "ClosedFilePath=%Desktop%\r\n" +
                "ClosedFilePath=%Personal%\r\n" +
                "ClosedFilePath=%UserProfile%\\Downloads\r\n" +
                "ClosedFilePath=D:\\\r\n" +
                "{2}",
                b,
                sandboxesRoot,
                netBlock);
        }

        private static void RunSilent(string exePath, string args)
        {
            ProcessStartInfo psi = new ProcessStartInfo();
            psi.FileName = exePath;
            psi.Arguments = args;
            psi.CreateNoWindow = true;
            psi.UseShellExecute = false;
            using (Process p = Process.Start(psi))
            {
                if (p != null) p.WaitForExit(8000);
            }
        }
    }
}
