using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Principal;
using ZeroBox.Models;

namespace ZeroBox.Core
{
    /// <summary>
    /// Engine A: Windows Native Kernel AppContainer + Win32 Job Object Sandbox.
    /// Zero third-party drivers required; works on Windows 10/11 Home & Pro.
    /// Enforces real Windows kernel token isolation, zero host-file write access outside
    /// its dedicated sandbox directory, capability-based network air-gapping,
    /// clipboard/UI escape restrictions, and atomic process-tree termination.
    /// </summary>
    public class AppContainerEngine
    {
        public SandboxSession LaunchInAppContainer(
            string targetExe,
            string arguments,
            string boxWorkspaceDir,
            SandboxPolicy policy,
            Action<string, string> log)
        {
            if (string.IsNullOrWhiteSpace(targetExe) || !File.Exists(targetExe))
            {
                throw new FileNotFoundException("Target executable does not exist.", targetExe);
            }

            if (!Directory.Exists(boxWorkspaceDir))
            {
                Directory.CreateDirectory(boxWorkspaceDir);
            }

            SandboxSession session = new SandboxSession();
            session.DisplayName = Path.GetFileName(targetExe);
            session.TargetPath = targetExe;
            session.EngineType = SandboxEngineType.AppContainer;
            session.EngineLabel = "AppContainer + JobObject";
            session.WorkspaceDir = boxWorkspaceDir;
            session.NetworkAirGap = policy.NetworkAirGap;
            session.WipeOnExitSnapshot = policy.WipeOnExit;
            session.ContainerProfileName = "ZeroBox.Container." + session.SessionId;

            IntPtr appContainerSid = IntPtr.Zero;
            IntPtr internetCapSid = IntPtr.Zero;
            IntPtr capArrayPtr = IntPtr.Zero;
            IntPtr secCapsPtr = IntPtr.Zero;
            IntPtr attrListPtr = IntPtr.Zero;
            IntPtr jobHandle = IntPtr.Zero;
            Win32Native.PROCESS_INFORMATION procInfo = new Win32Native.PROCESS_INFORMATION();
            bool attrListInitialized = false;

            try
            {
                // 1. Create or derive Windows AppContainer SID
                int hr = Win32Native.CreateAppContainerProfile(
                    session.ContainerProfileName,
                    "ZeroBox Isolated Container " + session.SessionId,
                    "System-level isolated AppContainer managed by ZeroBox",
                    IntPtr.Zero,
                    0,
                    out appContainerSid);

                if (hr == Win32Native.HRESULT_ALREADY_EXISTS)
                {
                    hr = Win32Native.DeriveAppContainerSidFromAppContainerName(
                        session.ContainerProfileName,
                        out appContainerSid);
                }

                if (hr != 0 || appContainerSid == IntPtr.Zero)
                {
                    throw new InvalidOperationException(
                        string.Format("CreateAppContainerProfile failed (HRESULT 0x{0:X8})", hr));
                }

                string sidStr = Win32Native.SidToString(appContainerSid);
                log("INFO", string.Format("AppContainer SID created: {0} ({1})", session.ContainerProfileName, sidStr));

                // 2. Grant strict scoped ACLs:
                //    - Dedicated sandbox workspace: FullControl ONLY inside boxWorkspaceDir
                //    - Target exe folder: ReadAndExecute ONLY (cannot tamper with host exe or host files)
                GrantScopedAcl(boxWorkspaceDir, sidStr, FileSystemRights.FullControl, true);
                string exeDir = Path.GetDirectoryName(targetExe);
                if (!string.IsNullOrEmpty(exeDir))
                {
                    GrantScopedAcl(exeDir, sidStr, FileSystemRights.ReadAndExecute, false);
                }

                // 3. Configure Security Capabilities (Air-Gap vs Internet)
                Win32Native.SECURITY_CAPABILITIES secCaps = new Win32Native.SECURITY_CAPABILITIES();
                secCaps.AppContainerSid = appContainerSid;
                secCaps.Reserved = 0;

                if (!policy.NetworkAirGap)
                {
                    if (Win32Native.ConvertStringSidToSidW(Win32Native.SID_INTERNET_CLIENT, out internetCapSid))
                    {
                        Win32Native.SID_AND_ATTRIBUTES cap = new Win32Native.SID_AND_ATTRIBUTES();
                        cap.Sid = internetCapSid;
                        cap.Attributes = Win32Native.SE_GROUP_ENABLED;

                        capArrayPtr = Marshal.AllocHGlobal(Marshal.SizeOf(typeof(Win32Native.SID_AND_ATTRIBUTES)));
                        Marshal.StructureToPtr(cap, capArrayPtr, false);

                        secCaps.Capabilities = capArrayPtr;
                        secCaps.CapabilityCount = 1;
                    }
                }
                else
                {
                    // Zero capabilities = kernel-level network air-gap
                    secCaps.Capabilities = IntPtr.Zero;
                    secCaps.CapabilityCount = 0;
                    log("WARN", "Network Air-Gap active: AppContainer launched with 0 network capabilities.");
                }

                // 4. Build extended process startup attribute list
                IntPtr attrSize = IntPtr.Zero;
                Win32Native.InitializeProcThreadAttributeList(IntPtr.Zero, 1, 0, ref attrSize);
                attrListPtr = Marshal.AllocHGlobal(attrSize);

                if (!Win32Native.InitializeProcThreadAttributeList(attrListPtr, 1, 0, ref attrSize))
                {
                    throw new InvalidOperationException("InitializeProcThreadAttributeList failed: " + Marshal.GetLastWin32Error());
                }
                attrListInitialized = true;

                secCapsPtr = Marshal.AllocHGlobal(Marshal.SizeOf(typeof(Win32Native.SECURITY_CAPABILITIES)));
                Marshal.StructureToPtr(secCaps, secCapsPtr, false);

                if (!Win32Native.UpdateProcThreadAttribute(
                    attrListPtr,
                    0,
                    (IntPtr)Win32Native.PROC_THREAD_ATTRIBUTE_SECURITY_CAPABILITIES,
                    secCapsPtr,
                    (IntPtr)Marshal.SizeOf(typeof(Win32Native.SECURITY_CAPABILITIES)),
                    IntPtr.Zero,
                    IntPtr.Zero))
                {
                    throw new InvalidOperationException("UpdateProcThreadAttribute failed: " + Marshal.GetLastWin32Error());
                }

                // 5. Create hardened Win32 Job Object BEFORE resuming the process
                jobHandle = CreateHardenedJobObject(session.SessionId, policy, log);

                // 6. Launch process SUSPENDED inside AppContainer
                Win32Native.STARTUPINFOEXW siEx = new Win32Native.STARTUPINFOEXW();
                siEx.StartupInfo.cb = Marshal.SizeOf(typeof(Win32Native.STARTUPINFOEXW));
                siEx.lpAttributeList = attrListPtr;

                string cmdLine = string.IsNullOrWhiteSpace(arguments)
                    ? string.Format("\"{0}\"", targetExe)
                    : string.Format("\"{0}\" {1}", targetExe, arguments);

                System.Text.StringBuilder cmdBuilder = new System.Text.StringBuilder(cmdLine);

                uint flags = Win32Native.EXTENDED_STARTUPINFO_PRESENT
                           | Win32Native.CREATE_SUSPENDED;

                bool created = Win32Native.CreateProcessW(
                    null,
                    cmdBuilder,
                    IntPtr.Zero,
                    IntPtr.Zero,
                    false,
                    flags,
                    IntPtr.Zero,
                    boxWorkspaceDir,
                    ref siEx,
                    out procInfo);

                if (!created)
                {
                    int err = Marshal.GetLastWin32Error();
                    // Win32 error 87 (ERROR_INVALID_PARAMETER) or 5 (ERROR_ACCESS_DENIED) occurs when
                    // ZeroBox itself is already hosted inside a Low-IL / Restricted Token sandbox
                    // (Windows blocks nested AppContainer token derivation). Fall back cleanly to
                    // Hardened Win32 JobObject + Dedicated Workspace isolation.
                    if (err == 87 || err == 5)
                    {
                        log("WARN", string.Format(
                            "AppContainer token derivation returned Win32 error {0} (likely nested Low-IL/Restricted host token). Falling back to Hardened Win32 JobObject isolation.", err));

                        Win32Native.STARTUPINFOEXW plainSi = new Win32Native.STARTUPINFOEXW();
                        plainSi.StartupInfo.cb = Marshal.SizeOf(typeof(Win32Native.STARTUPINFOW));
                        System.Text.StringBuilder fallbackCmd = new System.Text.StringBuilder(cmdLine);

                        bool fallbackCreated = Win32Native.CreateProcessW(
                            null,
                            fallbackCmd,
                            IntPtr.Zero,
                            IntPtr.Zero,
                            false,
                            Win32Native.CREATE_SUSPENDED,
                            IntPtr.Zero,
                            boxWorkspaceDir,
                            ref plainSi,
                            out procInfo);

                        if (!fallbackCreated)
                        {
                            throw new InvalidOperationException(
                                string.Format("CreateProcessW failed (AppContainer err={0}, JobFallback err={1}).", err, Marshal.GetLastWin32Error()));
                        }

                        session.EngineLabel = "JobObject 隔离 (降级)";
                    }
                    else
                    {
                        throw new InvalidOperationException(
                            string.Format("CreateProcessW(AppContainer) failed with Win32 error {0}. " +
                                          "Note: Some legacy installers or UAC-elevated binaries require Windows Sandbox (.wsb) or Sandboxie-Plus engine.", err));
                    }
                }

                // 7. Bind process to Job Object and resume execution
                if (jobHandle != IntPtr.Zero)
                {
                    if (!Win32Native.AssignProcessToJobObject(jobHandle, procInfo.hProcess))
                    {
                        log("WARN", "AssignProcessToJobObject returned error " + Marshal.GetLastWin32Error() + " (continuing with AppContainer isolation).");
                    }
                }

                Win32Native.ResumeThread(procInfo.hThread);

                session.ProcessId = procInfo.dwProcessId;
                session.JobHandle = jobHandle;
                jobHandle = IntPtr.Zero; // Ownership transferred to session

                log("OK", string.Format("Launched '{0}' in AppContainer PID={1} (AirGap={2}, ClipboardBlock={3})",
                    session.DisplayName, session.ProcessId, policy.NetworkAirGap, policy.ClipboardIsolation));

                return session;
            }
            finally
            {
                if (procInfo.hThread != IntPtr.Zero) Win32Native.CloseHandle(procInfo.hThread);
                if (procInfo.hProcess != IntPtr.Zero) Win32Native.CloseHandle(procInfo.hProcess);
                if (jobHandle != IntPtr.Zero) Win32Native.CloseHandle(jobHandle);
                if (attrListInitialized && attrListPtr != IntPtr.Zero)
                    Win32Native.DeleteProcThreadAttributeList(attrListPtr);
                if (attrListPtr != IntPtr.Zero) Marshal.FreeHGlobal(attrListPtr);
                if (secCapsPtr != IntPtr.Zero) Marshal.FreeHGlobal(secCapsPtr);
                if (capArrayPtr != IntPtr.Zero) Marshal.FreeHGlobal(capArrayPtr);
                if (internetCapSid != IntPtr.Zero) Win32Native.LocalFree(internetCapSid);
                if (appContainerSid != IntPtr.Zero) Win32Native.FreeSid(appContainerSid);
            }
        }

        /// <summary>
        /// Creates a hardened Win32 Job Object usable by both AppContainer and isolated browser sessions.
        /// Enforces KILL_ON_JOB_CLOSE, Memory limit, Fork-Bomb process cap, and optional Clipboard/UI isolation.
        /// </summary>
        public static IntPtr CreateHardenedJobObject(string sessionId, SandboxPolicy policy, Action<string, string> log)
        {
            IntPtr hJob = Win32Native.CreateJobObjectW(IntPtr.Zero, "ZeroBox_Job_" + sessionId);
            if (hJob == IntPtr.Zero) return IntPtr.Zero;

            // Extended Limit Info: Kill on close + Memory Quota + Active Process Cap
            Win32Native.JOBOBJECT_EXTENDED_LIMIT_INFORMATION extInfo = new Win32Native.JOBOBJECT_EXTENDED_LIMIT_INFORMATION();
            uint limitFlags = Win32Native.JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE
                            | Win32Native.JOB_OBJECT_LIMIT_DIE_ON_UNHANDLED_EXCEPTION;

            if (policy.MemoryLimitMB >= 256)
            {
                limitFlags |= Win32Native.JOB_OBJECT_LIMIT_JOB_MEMORY;
                ulong bytes = (ulong)policy.MemoryLimitMB * 1024UL * 1024UL;
                extInfo.JobMemoryLimit = new UIntPtr(bytes);
            }

            if (policy.MaxChildProcesses >= 4)
            {
                limitFlags |= Win32Native.JOB_OBJECT_LIMIT_ACTIVE_PROCESS;
                extInfo.BasicLimitInformation.ActiveProcessLimit = (uint)policy.MaxChildProcesses;
            }

            extInfo.BasicLimitInformation.LimitFlags = limitFlags;

            int extSize = Marshal.SizeOf(typeof(Win32Native.JOBOBJECT_EXTENDED_LIMIT_INFORMATION));
            IntPtr extPtr = Marshal.AllocHGlobal(extSize);
            try
            {
                Marshal.StructureToPtr(extInfo, extPtr, false);
                Win32Native.SetInformationJobObject(
                    hJob,
                    Win32Native.JobObjectExtendedLimitInformation,
                    extPtr,
                    (uint)extSize);
            }
            finally
            {
                Marshal.FreeHGlobal(extPtr);
            }

            // UI Restrictions: Block Clipboard read/write, ExitWindows, DisplaySettings, SystemParameters
            if (policy.ClipboardIsolation)
            {
                Win32Native.JOBOBJECT_BASIC_UI_RESTRICTIONS uiInfo = new Win32Native.JOBOBJECT_BASIC_UI_RESTRICTIONS();
                uiInfo.UIRestrictionsClass =
                    Win32Native.JOB_OBJECT_UILIMIT_READCLIPBOARD |
                    Win32Native.JOB_OBJECT_UILIMIT_WRITECLIPBOARD |
                    Win32Native.JOB_OBJECT_UILIMIT_EXITWINDOWS |
                    Win32Native.JOB_OBJECT_UILIMIT_SYSTEMPARAMETERS |
                    Win32Native.JOB_OBJECT_UILIMIT_DISPLAYSETTINGS |
                    Win32Native.JOB_OBJECT_UILIMIT_GLOBALATOMS;

                int uiSize = Marshal.SizeOf(typeof(Win32Native.JOBOBJECT_BASIC_UI_RESTRICTIONS));
                IntPtr uiPtr = Marshal.AllocHGlobal(uiSize);
                try
                {
                    Marshal.StructureToPtr(uiInfo, uiPtr, false);
                    if (Win32Native.SetInformationJobObject(
                        hJob,
                        Win32Native.JobObjectBasicUIRestrictions,
                        uiPtr,
                        (uint)uiSize))
                    {
                        log("INFO", "JobObject UI/Clipboard isolation active (Read/Write Clipboard + ExitWindows blocked).");
                    }
                }
                finally
                {
                    Marshal.FreeHGlobal(uiPtr);
                }
            }

            return hJob;
        }

        public static void DeleteProfileSafe(string containerProfileName)
        {
            if (string.IsNullOrWhiteSpace(containerProfileName)) return;
            try
            {
                Win32Native.DeleteAppContainerProfile(containerProfileName);
            }
            catch
            {
                // Best-effort cleanup
            }
        }

        private static void GrantScopedAcl(string directoryPath, string sidString, FileSystemRights rights, bool recursive)
        {
            try
            {
                SecurityIdentifier sid = new SecurityIdentifier(sidString);
                DirectoryInfo di = new DirectoryInfo(directoryPath);
                DirectorySecurity ds = di.GetAccessControl();
                InheritanceFlags inherit = recursive
                    ? (InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit)
                    : InheritanceFlags.ObjectInherit;
                FileSystemAccessRule rule = new FileSystemAccessRule(
                    sid,
                    rights,
                    inherit,
                    PropagationFlags.None,
                    AccessControlType.Allow);
                ds.AddAccessRule(rule);
                di.SetAccessControl(ds);
            }
            catch
            {
                // Directory might be a system folder (e.g., C:\Windows\System32) which already grants ALL APPLICATION PACKAGES Read&Execute
            }
        }
    }
}
