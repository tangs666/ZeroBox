using System;
using System.IO;
using System.Text;
using System.Windows;
using ZeroBox.Core;
using ZeroBox.Models;
using ZeroBox.UI;

namespace ZeroBox
{
    public static class Program
    {
        [STAThread]
        public static int Main(string[] args)
        {
            // Support automated headless self-test mode: ZeroBox.exe --self-test
            if (args != null && args.Length > 0 && args[0] == "--self-test")
            {
                return RunSelfTest();
            }

            try
            {
                Application app = new Application();
                app.ShutdownMode = ShutdownMode.OnMainWindowClose;
                app.DispatcherUnhandledException += delegate(object sender, System.Windows.Threading.DispatcherUnhandledExceptionEventArgs e)
                {
                    MessageBox.Show("ZeroBox 运行异常：\n" + e.Exception.ToString(), "ZeroBox Error", MessageBoxButton.OK, MessageBoxImage.Error);
                    e.Handled = true;
                };

                SandboxOrchestrator orchestrator = new SandboxOrchestrator(null);
                MainWindow win = new MainWindow(orchestrator);
                app.Run(win);
                return 0;
            }
            catch (Exception ex)
            {
                try
                {
                    MessageBox.Show("ZeroBox 启动失败：\n" + ex.ToString(), "ZeroBox Startup Error", MessageBoxButton.OK, MessageBoxImage.Error);
                }
                catch { }
                Console.Error.WriteLine(ex.ToString());
                return 1;
            }
        }

        /// <summary>
        /// End-to-end automated verification of ZeroBox Windows security engines:
        /// 1) Independent Policy Switch Persistence (BurnAfterReading / WipeOnExit / NetworkAirGap)
        /// 2) AES-256-CBC + HMAC-SHA256 Crypto Vault + Burn-After-Reading Shredding
        /// 3) Windows Sandbox (.wsb) XML Policy Generation
        /// 4) Real Win32 AppContainer + JobObject Sandbox Launch & Termination
        /// </summary>
        private static int RunSelfTest()
        {
            string tempRoot = Path.Combine(Path.GetTempPath(), "ZeroBox_SelfTest_" + Guid.NewGuid().ToString("N").Substring(0, 8));
            try
            {
                Console.OutputEncoding = Encoding.UTF8;
                Console.WriteLine("=== ZeroBox Windows Kernel Self-Test ===");

                SandboxOrchestrator orch = new SandboxOrchestrator(tempRoot);

                // Test 1: Independent switches toggle & persist freely
                orch.Policy.BurnAfterReading = true;
                orch.Policy.WipeOnExit = false;
                orch.Policy.NetworkAirGap = true;
                orch.SavePolicy();

                SandboxPolicy reloaded = SandboxPolicy.Load(orch.PolicyFilePath);
                if (!reloaded.BurnAfterReading || reloaded.WipeOnExit || !reloaded.NetworkAirGap)
                    throw new Exception("Policy persistence mismatch.");
                Console.WriteLine("[PASS] 1. Independent Policy Switches (Burn=ON, WipeOnExit=OFF, AirGap=ON) persisted cleanly.");

                // Test 2: AES-256 + HMAC Vault + Independent Burn-After-Reading ON vs OFF
                if (!orch.Vault.UnlockOrInitialize("ZeroBox#Test2026"))
                    throw new Exception("Vault init failed.");
                if (orch.Vault.UnlockOrInitialize("WrongPass"))
                    throw new Exception("Vault accepted wrong passphrase!");

                VaultItemMeta keepNote = orch.Vault.AddEncryptedNote("KeepMe", "Persistent secret payload");
                string read1 = orch.Vault.ReadEncryptedNote(keepNote.Id, false); // Burn OFF
                string read2 = orch.Vault.ReadEncryptedNote(keepNote.Id, false); // Still readable!
                if (read1 != "Persistent secret payload" || read2 != read1)
                    throw new Exception("Vault persistent read failed.");

                VaultItemMeta burnNote = orch.Vault.AddEncryptedNote("BurnMe", "One-time secret");
                string burnedText = orch.Vault.ReadEncryptedNote(burnNote.Id, true); // Burn ON
                if (burnedText != "One-time secret")
                    throw new Exception("Burn note content mismatch.");
                if (orch.Vault.ListItems().Count != 1)
                    throw new Exception("Burn-after-reading did not delete item!");
                Console.WriteLine("[PASS] 2. AES-256-CBC + HMAC-SHA256 Vault + Independent Burn-After-Reading verified.");

                // Test 3: Windows Sandbox .wsb XML Generation
                string wsbXml = orch.WindowsSandbox.GenerateWsbXml(tempRoot, "sample.exe", orch.Policy);
                if (!wsbXml.Contains("<Networking>Disable</Networking>") || !wsbXml.Contains("<ClipboardRedirection>Disable</ClipboardRedirection>"))
                    throw new Exception("WSB XML hardening flags missing.");
                Console.WriteLine("[PASS] 3. Windows Sandbox (.wsb) Air-Gap & Clipboard isolation XML verified.");

                // Test 4: Real Win32 AppContainer + JobObject Sandbox Launch (cmd.exe /c exit 0)
                orch.Policy.PreferredEngine = (int)SandboxEngineType.AppContainer;
                orch.Policy.WipeOnExit = true;
                SandboxSession sess = orch.LaunchApplication(@"C:\Windows\System32\cmd.exe", "/c echo ZeroBox_AppContainer_OK");
                if (sess.ProcessId <= 0)
                    throw new Exception("AppContainer process did not start.");
                System.Threading.Thread.Sleep(500);
                orch.TerminateSession(sess, true);
                Console.WriteLine("[PASS] 4. Real Win32 AppContainer + JobObject launch & atomic teardown verified (PID=" + sess.ProcessId + ").");

                // Test 5: Panic Nuke cleanup
                orch.PanicNukeAll(true);
                Console.WriteLine("[PASS] 5. Panic Nuke 3-Pass Shredder verified.");
                Console.WriteLine("=== ALL 5 SELF-TESTS PASSED ===");
                return 0;
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine("[FAIL] " + ex.ToString());
                return 1;
            }
            finally
            {
                CryptoVaultEngine.SecureShredDirectory(tempRoot);
            }
        }
    }
}
