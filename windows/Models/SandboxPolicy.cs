using System;
using System.IO;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;

namespace ZeroBox.Models
{
    public enum SandboxEngineType
    {
        SandboxiePlus = 0,   // Full virtual C: + registry + .exe/.msi installer support (Recommended)
        AppContainer = 1,    // Lightweight native Windows kernel container (no driver needed)
        WindowsSandbox = 2   // Hyper-V disposable VM (Windows Pro/Enterprise only)
    }

    [DataContract]
    public class SandboxPolicy
    {
        // Independent switch 1: Burn After Reading (NOT locked)
        [DataMember]
        public bool BurnAfterReading { get; set; }

        // Independent switch 2: Wipe On Exit (NOT locked)
        [DataMember]
        public bool WipeOnExit { get; set; }

        // Independent switch 3: Network Air-Gap Isolation
        [DataMember]
        public bool NetworkAirGap { get; set; }

        // Independent switch 4: Clipboard & Host Escape Isolation
        [DataMember]
        public bool ClipboardIsolation { get; set; }

        // Independent switch 5: Anti-Screenshot / Capture Shield
        [DataMember]
        public bool AntiCapture { get; set; }

        // Independent switch 6: Strict Host Read/Write Isolation (ClosedFilePath blocks host Desktop/Docs/Downloads/D:)
        [DataMember]
        public bool StrictHostIsolation { get; set; }

        // Allow installers inside sandbox to simulate Admin Rights safely (FakeAdminRights)
        [DataMember]
        public bool FakeAdminInSandbox { get; set; }

        // Active sandbox name (e.g. ZeroBox_Main, ZeroBox_Hazard)
        [DataMember]
        public string ActiveBoxName { get; set; }

        // Resource quotas
        [DataMember]
        public int MemoryLimitMB { get; set; }

        [DataMember]
        public int MaxChildProcesses { get; set; }

        // Preferred engine
        [DataMember]
        public int PreferredEngine { get; set; }

        // Default URL for isolated browser
        [DataMember]
        public string BrowserHomeUrl { get; set; }

        public SandboxPolicy()
        {
            ApplyDefaults();
        }

        [OnDeserializing]
        private void OnDeserializing(StreamingContext ctx)
        {
            ApplyDefaults();
        }

        private void ApplyDefaults()
        {
            BurnAfterReading = false;
            WipeOnExit = false;
            NetworkAirGap = false;
            ClipboardIsolation = true;
            AntiCapture = false;
            StrictHostIsolation = true;
            FakeAdminInSandbox = true;
            ActiveBoxName = "ZeroBox_Main";
            MemoryLimitMB = 4096;
            MaxChildProcesses = 128;
            PreferredEngine = (int)SandboxEngineType.SandboxiePlus;
            BrowserHomeUrl = "https://cn.bing.com";
        }

        public SandboxEngineType GetEngineType()
        {
            if (PreferredEngine == (int)SandboxEngineType.AppContainer)
                return SandboxEngineType.AppContainer;
            if (PreferredEngine == (int)SandboxEngineType.WindowsSandbox)
                return SandboxEngineType.WindowsSandbox;
            return SandboxEngineType.SandboxiePlus;
        }

        public static SandboxPolicy Load(string path)
        {
            try
            {
                if (!File.Exists(path)) return new SandboxPolicy();
                byte[] bytes = File.ReadAllBytes(path);
                using (MemoryStream ms = new MemoryStream(bytes))
                {
                    DataContractJsonSerializer ser = new DataContractJsonSerializer(typeof(SandboxPolicy));
                    SandboxPolicy p = (SandboxPolicy)ser.ReadObject(ms);
                    if (p == null) return new SandboxPolicy();
                    if (string.IsNullOrWhiteSpace(p.ActiveBoxName)) p.ActiveBoxName = "ZeroBox_Main";
                    if (string.IsNullOrWhiteSpace(p.BrowserHomeUrl)) p.BrowserHomeUrl = "https://cn.bing.com";
                    return p;
                }
            }
            catch
            {
                return new SandboxPolicy();
            }
        }

        public void Save(string path)
        {
            try
            {
                string dir = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                {
                    Directory.CreateDirectory(dir);
                }
                using (MemoryStream ms = new MemoryStream())
                {
                    DataContractJsonSerializer ser = new DataContractJsonSerializer(typeof(SandboxPolicy));
                    ser.WriteObject(ms, this);
                    File.WriteAllBytes(path, ms.ToArray());
                }
            }
            catch
            {
                // Non-fatal
            }
        }
    }

    public class InstalledSandboxApp
    {
        public string Name { get; set; }
        public string VirtualLaunchPath { get; set; } // Real path inside virtual drive, e.g. C:\Program Files\...
        public string HostFilePath { get; set; }      // Physical path on D:\ZeroBox\Sandboxes\...\drive\C\...
        public string SourceKind { get; set; }        // "快捷方式" / "主程序"
    }
}
