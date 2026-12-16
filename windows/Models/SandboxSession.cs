using System;

namespace ZeroBox.Models
{
    public class SandboxSession
    {
        public string SessionId { get; set; }
        public string DisplayName { get; set; }
        public string TargetPath { get; set; }
        public string EngineLabel { get; set; }
        public SandboxEngineType EngineType { get; set; }
        public bool IsBrowserSession { get; set; }
        public int ProcessId { get; set; }
        public IntPtr JobHandle { get; set; }
        public string ContainerProfileName { get; set; }
        public string SandboxieBoxName { get; set; }
        public string WorkspaceDir { get; set; }
        public bool NetworkAirGap { get; set; }
        public bool WipeOnExitSnapshot { get; set; }
        public DateTime StartedAt { get; set; }
        public string Status { get; set; }
        public string MemoryText { get; set; }

        public string NetworkBadge
        {
            get { return NetworkAirGap ? "已断网 Air-Gap" : "联网隔离"; }
        }

        public SandboxSession()
        {
            SessionId = Guid.NewGuid().ToString("N").Substring(0, 8).ToUpperInvariant();
            StartedAt = DateTime.Now;
            Status = "运行中";
            MemoryText = "--";
            JobHandle = IntPtr.Zero;
        }
    }

    public class AuditEntry
    {
        public string Timestamp { get; set; }
        public string Level { get; set; }
        public string Source { get; set; }
        public string Message { get; set; }

        public AuditEntry(string level, string source, string message)
        {
            Timestamp = DateTime.Now.ToString("HH:mm:ss");
            Level = level;
            Source = source;
            Message = message;
        }
    }
}
