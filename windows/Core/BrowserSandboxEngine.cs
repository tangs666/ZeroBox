using System;
using System.Diagnostics;
using System.IO;
using ZeroBox.Models;

namespace ZeroBox.Core
{
    /// <summary>
    /// Isolated Privacy Browser Engine v2.0.
    /// Fixes Edge/Chrome startup crash by avoiding conflicting Chromium JobObject UI/Memory hooks,
    /// routes through Sandboxie-Plus kernel virtualization when available, and uses clean isolated
    /// --user-data-dir profiles on the user's chosen drive (e.g. D:\ZeroBox\BrowserSessions).
    /// </summary>
    public class BrowserSandboxEngine
    {
        public class BrowserInfo
        {
            public string Name { get; set; }
            public string ExecutablePath { get; set; }
            public string IncognitoFlag { get; set; }
        }

        public BrowserInfo DetectBrowser()
        {
            string localApp = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string progFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
            string progFilesX86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);

            BrowserInfo[] candidates = new BrowserInfo[]
            {
                new BrowserInfo { Name = "Microsoft Edge", ExecutablePath = Path.Combine(progFilesX86, @"Microsoft\Edge\Application\msedge.exe"), IncognitoFlag = "--inprivate" },
                new BrowserInfo { Name = "Microsoft Edge", ExecutablePath = Path.Combine(progFiles, @"Microsoft\Edge\Application\msedge.exe"), IncognitoFlag = "--inprivate" },
                new BrowserInfo { Name = "Google Chrome", ExecutablePath = Path.Combine(progFiles, @"Google\Chrome\Application\chrome.exe"), IncognitoFlag = "--incognito" },
                new BrowserInfo { Name = "Google Chrome", ExecutablePath = Path.Combine(progFilesX86, @"Google\Chrome\Application\chrome.exe"), IncognitoFlag = "--incognito" },
                new BrowserInfo { Name = "Google Chrome", ExecutablePath = Path.Combine(localApp, @"Google\Chrome\Application\chrome.exe"), IncognitoFlag = "--incognito" },
                new BrowserInfo { Name = "Brave Browser", ExecutablePath = Path.Combine(progFiles, @"BraveSoftware\Brave-Browser\Application\brave.exe"), IncognitoFlag = "--incognito" }
            };

            for (int i = 0; i < candidates.Length; i++)
            {
                if (File.Exists(candidates[i].ExecutablePath))
                {
                    return candidates[i];
                }
            }
            return null;
        }

        public SandboxSession LaunchIsolatedBrowser(
            string startUrl,
            string browserSessionsRoot,
            string sandboxesRoot,
            SandboxPolicy policy,
            SandboxieEngine sandboxieEngine,
            Action<string, string> log)
        {
            BrowserInfo browser = DetectBrowser();
            if (browser == null)
            {
                throw new FileNotFoundException("未检测到 Microsoft Edge / Google Chrome / Brave 浏览器。");
            }

            string safeUrl = string.IsNullOrWhiteSpace(startUrl) ? "https://cn.bing.com" : startUrl.Trim();
            if (!safeUrl.StartsWith("http://", StringComparison.OrdinalIgnoreCase) &&
                !safeUrl.StartsWith("https://", StringComparison.OrdinalIgnoreCase) &&
                !safeUrl.Equals("about:blank", StringComparison.OrdinalIgnoreCase))
            {
                safeUrl = "https://" + safeUrl;
            }

            string airGapFlags = policy.NetworkAirGap
                ? " --proxy-server=http://127.0.0.1:1 --host-resolver-rules=\"MAP * ~NOTFOUND , EXCLUDE 127.0.0.1\""
                : string.Empty;

            // Mode A (BEST): Sandboxie-Plus kernel virtualization is installed -> run full browser INSIDE kernel sandbox!
            // CRITICAL: Pass virtual --user-data-dir="C:\ZeroBox_BrowserProfile" so Edge/Chrome NEVER tries to access
            // the host's ClosedFilePath-protected %LocalAppData%\Microsoft\Edge\User Data folder!
            if (sandboxieEngine != null && sandboxieEngine.IsAvailable())
            {
                string boxName = string.IsNullOrWhiteSpace(policy.ActiveBoxName) ? "ZeroBox_Main" : policy.ActiveBoxName;
                string virtualProfile = policy.WipeOnExit
                    ? @"C:\ZeroBox_BrowserProfile_" + Guid.NewGuid().ToString("N").Substring(0, 6)
                    : @"C:\ZeroBox_BrowserProfile";
                string sbieArgs = string.Format(
                    "--user-data-dir=\"{0}\" {1} --no-first-run --no-default-browser-check --new-window{2} \"{3}\"",
                    virtualProfile, browser.IncognitoFlag, airGapFlags, safeUrl);

                SandboxSession sbieSession = sandboxieEngine.LaunchInSandboxie(
                    browser.ExecutablePath,
                    sbieArgs,
                    sandboxesRoot,
                    boxName,
                    policy,
                    log);
                sbieSession.DisplayName = browser.Name + " (内核沙盒浏览器)";
                sbieSession.IsBrowserSession = true;
                return sbieSession;
            }

            // Mode B (Standalone Lightweight Isolated Profile): clean isolated --user-data-dir on chosen drive
            // NOTE: Do NOT attach restrictive JobObject UI/Memory limits directly to Chromium, because Chromium
            // spawns its own multi-process GPU/Renderer sandboxes and exits if parent JobObject blocks SystemParameters.
            SandboxSession session = new SandboxSession();
            session.DisplayName = browser.Name + " (独立隔离浏览器)";
            session.TargetPath = browser.ExecutablePath;
            session.NetworkAirGap = policy.NetworkAirGap;
            session.WipeOnExitSnapshot = policy.WipeOnExit;
            session.IsBrowserSession = true;
            session.EngineType = SandboxEngineType.AppContainer;
            session.EngineLabel = "独立配置隔离浏览器";

            string profileDir = policy.WipeOnExit
                ? Path.Combine(browserSessionsRoot, "Ephemeral_" + session.SessionId)
                : Path.Combine(browserSessionsRoot, "Persistent_Profile");

            if (!Directory.Exists(profileDir)) Directory.CreateDirectory(profileDir);
            session.WorkspaceDir = profileDir;

            string args = string.Format(
                "--user-data-dir=\"{0}\" {1} --new-window --no-first-run --no-default-browser-check " +
                "--disable-sync --disable-features=AutofillServerCommunication{2} \"{3}\"",
                profileDir,
                browser.IncognitoFlag,
                airGapFlags,
                safeUrl);

            ProcessStartInfo psi = new ProcessStartInfo();
            psi.FileName = browser.ExecutablePath;
            psi.Arguments = args;
            psi.UseShellExecute = true;

            Process proc = Process.Start(psi);
            session.ProcessId = proc != null ? proc.Id : 0;
            session.Status = "隔离浏览中";
            session.MemoryText = "独立进程";

            log("OK", string.Format("已启动独立隔离 {0} | 配置目录={1} | 断网={2} | 退出清空={3}",
                browser.Name, profileDir, policy.NetworkAirGap, policy.WipeOnExit));

            return session;
        }
    }
}
