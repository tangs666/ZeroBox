using System;
using System.Diagnostics;
using System.IO;
using System.Security;
using System.Text;
using ZeroBox.Models;

namespace ZeroBox.Core
{
    /// <summary>
    /// Engine B: Windows Sandbox (.wsb) Hyper-V Hardware-Virtualization Micro-VM Engine.
    /// Provides full disposable Windows OS isolation — ideal for testing untrusted/high-risk binaries.
    /// </summary>
    public class WindowsSandboxEngine
    {
        private const string WsbExecutable = @"C:\Windows\System32\WindowsSandbox.exe";

        public bool IsAvailable()
        {
            return File.Exists(WsbExecutable);
        }

        public string GenerateWsbXml(
            string stagedDropFolder,
            string targetExeFileName,
            SandboxPolicy policy)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("<Configuration>");
            sb.AppendLine("  <VGpu>Default</VGpu>");
            sb.AppendLine(string.Format("  <Networking>{0}</Networking>", policy.NetworkAirGap ? "Disable" : "Default"));
            sb.AppendLine(string.Format("  <ClipboardRedirection>{0}</ClipboardRedirection>", policy.ClipboardIsolation ? "Disable" : "Default"));
            sb.AppendLine("  <AudioInput>Disable</AudioInput>");
            sb.AppendLine("  <VideoInput>Disable</VideoInput>");
            sb.AppendLine("  <PrinterRedirection>Disable</PrinterRedirection>");
            sb.AppendLine("  <ProtectedClient>Enable</ProtectedClient>");

            int mem = policy.MemoryLimitMB >= 1024 ? policy.MemoryLimitMB : 2048;
            sb.AppendLine(string.Format("  <MemoryInMB>{0}</MemoryInMB>", mem));

            if (!string.IsNullOrWhiteSpace(stagedDropFolder) && Directory.Exists(stagedDropFolder))
            {
                sb.AppendLine("  <MappedFolders>");
                sb.AppendLine("    <MappedFolder>");
                sb.AppendLine(string.Format("      <HostFolder>{0}</HostFolder>", SecurityElement.Escape(stagedDropFolder)));
                sb.AppendLine("      <SandboxFolder>C:\\Users\\WDAGUtilityAccount\\Desktop\\ZeroBox_Drop</SandboxFolder>");
                sb.AppendLine("      <ReadOnly>true</ReadOnly>");
                sb.AppendLine("    </MappedFolder>");
                sb.AppendLine("  </MappedFolders>");
            }

            if (!string.IsNullOrWhiteSpace(targetExeFileName))
            {
                string safeName = SecurityElement.Escape(targetExeFileName);
                sb.AppendLine("  <LogonCommand>");
                sb.AppendLine(string.Format("    <Command>cmd /c start \"\" \"C:\\Users\\WDAGUtilityAccount\\Desktop\\ZeroBox_Drop\\{0}\"</Command>", safeName));
                sb.AppendLine("  </LogonCommand>");
            }

            sb.AppendLine("</Configuration>");
            return sb.ToString();
        }

        public SandboxSession LaunchInWindowsSandbox(
            string targetExe,
            string boxWorkspaceDir,
            SandboxPolicy policy,
            Action<string, string> log)
        {
            if (!Directory.Exists(boxWorkspaceDir))
            {
                Directory.CreateDirectory(boxWorkspaceDir);
            }

            string dropDir = Path.Combine(boxWorkspaceDir, "Drop_ReadOnly");
            if (!Directory.Exists(dropDir)) Directory.CreateDirectory(dropDir);

            string targetName = string.Empty;
            if (!string.IsNullOrWhiteSpace(targetExe) && File.Exists(targetExe))
            {
                targetName = Path.GetFileName(targetExe);
                File.Copy(targetExe, Path.Combine(dropDir, targetName), true);
            }

            string wsbXml = GenerateWsbXml(dropDir, targetName, policy);
            string wsbFilePath = Path.Combine(boxWorkspaceDir, "ZeroBox_Session.wsb");
            File.WriteAllText(wsbFilePath, wsbXml, Encoding.UTF8);

            if (!IsAvailable())
            {
                log("WARN", "WindowsSandbox.exe not found on this OS edition/config. Saved .wsb profile to: " + wsbFilePath);
                throw new InvalidOperationException(
                    "当前系统未启用 Windows Sandbox（需要 Windows 10/11 专业版或企业版并开启 Hyper-V/沙盒功能）。\n" +
                    "ZeroBox 已为你生成 .wsb 配置文件：" + wsbFilePath + "\n" +
                    "你也可以切换到【AppContainer 内核沙盒】引擎（家庭版/专业版免安装直接运行）或安装 Sandboxie-Plus。");
            }

            ProcessStartInfo psi = new ProcessStartInfo();
            psi.FileName = WsbExecutable;
            psi.Arguments = string.Format("\"{0}\"", wsbFilePath);
            psi.UseShellExecute = true;

            Process proc = Process.Start(psi);

            SandboxSession session = new SandboxSession();
            session.DisplayName = string.IsNullOrEmpty(targetName) ? "Windows Sandbox VM" : targetName;
            session.TargetPath = targetExe ?? wsbFilePath;
            session.EngineType = SandboxEngineType.WindowsSandbox;
            session.EngineLabel = "Windows Sandbox (Hyper-V)";
            session.ProcessId = proc != null ? proc.Id : 0;
            session.WorkspaceDir = boxWorkspaceDir;
            session.NetworkAirGap = policy.NetworkAirGap;
            session.WipeOnExitSnapshot = policy.WipeOnExit;

            log("OK", string.Format("Launched Hyper-V Windows Sandbox VM (AirGap={0}, ClipboardBlock={1}, RAM={2}MB)",
                policy.NetworkAirGap, policy.ClipboardIsolation, policy.MemoryLimitMB));
            return session;
        }
    }
}
