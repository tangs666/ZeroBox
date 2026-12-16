using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;
using ZeroBox.Core;
using ZeroBox.Models;

namespace ZeroBox.UI
{
    public class MainWindow : Window
    {
        private readonly SandboxOrchestrator _orch;
        private readonly DispatcherTimer _refreshTimer;

        private Grid _contentHost;
        private readonly Dictionary<string, FrameworkElement> _pages = new Dictionary<string, FrameworkElement>();
        private readonly Dictionary<string, Button> _navButtons = new Dictionary<string, Button>();

        // Top Drive & Status Bar
        private TextBlock _storagePathText;
        private TextBlock _statusBarText;

        // Workspace Page (Page 1 - Main Sandbox Playground)
        private Border _kernelBannerBorder;
        private TextBlock _kernelStatusTitle;
        private TextBlock _kernelStatusDesc;
        private Button _installKernelBtn;
        private ComboBox _boxSelectorCombo;
        private ListBox _installedAppsList;
        private List<InstalledSandboxApp> _installedAppsCache = new List<InstalledSandboxApp>();

        // Policy Switches Page
        private TextBlock _strictIsoStatusHint;
        private TextBlock _burnStatusHint;
        private TextBlock _wipeStatusHint;
        private TextBlock _airGapStatusHint;
        private TextBlock _clipStatusHint;
        private TextBlock _captureStatusHint;

        // Advanced App Launch & Monitor Page
        private TextBox _exePathBox;
        private TextBox _exeArgsBox;
        private ComboBox _engineCombo;
        private ListBox _sessionList;

        // Browser Page
        private TextBox _browserUrlBox;
        private TextBlock _browserPolicySummary;

        // Vault Page
        private TextBlock _vaultStatusText;
        private PasswordBox _vaultPassBox;
        private Button _vaultUnlockBtn;
        private Button _vaultLockBtn;
        private StackPanel _vaultUnlockedPanel;
        private TextBox _noteTitleBox;
        private TextBox _noteBodyBox;
        private CheckBox _shredOrigCheck;
        private ListBox _vaultListBox;

        // Audit Page
        private TextBox _memLimitBox;
        private TextBox _maxProcBox;
        private ListBox _auditListBox;

        public MainWindow(SandboxOrchestrator orchestrator)
        {
            _orch = orchestrator;

            Title = "ZeroBox 零界沙盒 v2.1 — 全功能系统级隔离空间";
            Width = 1180;
            Height = 790;
            MinWidth = 980;
            MinHeight = 660;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            Background = UiTheme.BgBase;
            Foreground = UiTheme.TextPrimary;
            FontFamily = new FontFamily("Segoe UI, Microsoft YaHei UI");
            AllowDrop = true;
            Drop += OnWindowFileDrop;

            BuildLayout();

            _orch.AuditLogged += delegate(AuditEntry entry)
            {
                Dispatcher.BeginInvoke(new Action(RefreshAuditList));
            };

            Loaded += delegate
            {
                ApplyAntiCaptureAffinity();
                RefreshKernelStatusUI();
                RefreshInstalledAppsList();
                SwitchPage("workspace");
                RefreshAuditList();
            };

            Closing += delegate
            {
                if (_refreshTimer != null) _refreshTimer.Stop();
                _orch.HandleApplicationExit();
            };

            _refreshTimer = new DispatcherTimer();
            _refreshTimer.Interval = TimeSpan.FromSeconds(2);
            _refreshTimer.Tick += delegate
            {
                _orch.RefreshSessions();
                RefreshSessionList();
            };
            _refreshTimer.Start();
        }

        private void BuildLayout()
        {
            Grid root = new Grid();
            root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(232) });
            root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            // Left Sidebar
            Border sidebar = new Border
            {
                Background = UiTheme.BgSidebar,
                BorderBrush = UiTheme.BorderSubtle,
                BorderThickness = new Thickness(0, 0, 1, 0),
                Padding = new Thickness(16, 20, 16, 16)
            };

            DockPanel sideDock = new DockPanel();

            StackPanel brand = new StackPanel { Margin = new Thickness(4, 0, 4, 22) };
            brand.Children.Add(new TextBlock
            {
                Text = "ZEROBOX v2.1",
                Foreground = UiTheme.AccentCyan,
                FontSize = 21,
                FontWeight = FontWeights.ExtraBold
            });
            brand.Children.Add(new TextBlock
            {
                Text = "零界全功能系统级沙盒",
                Foreground = UiTheme.TextSecondary,
                FontSize = 12,
                Margin = new Thickness(0, 2, 0, 0)
            });
            DockPanel.SetDock(brand, Dock.Top);
            sideDock.Children.Add(brand);

            // Bottom Panic Button
            StackPanel bottomBox = new StackPanel { Margin = new Thickness(0, 12, 0, 0) };
            Button panicBtn = UiTheme.CreateActionButton("核爆一键销毁全部沙盒", UiTheme.AccentCrimson, true);
            panicBtn.Click += OnPanicNukeClicked;
            bottomBox.Children.Add(panicBtn);

            bottomBox.Children.Add(new TextBlock
            {
                Text = "支持直接拖拽 .exe / .msi 到窗口\n在沙盒内安装任意软件，零污染宿主机",
                Foreground = UiTheme.TextMuted,
                FontSize = 11,
                Margin = new Thickness(2, 10, 2, 0),
                TextWrapping = TextWrapping.Wrap
            });
            DockPanel.SetDock(bottomBox, Dock.Bottom);
            sideDock.Children.Add(bottomBox);

            // Navigation
            StackPanel navStack = new StackPanel();
            AddNavItem(navStack, "workspace", "沙盒游乐场 & 装软件");
            AddNavItem(navStack, "switches", "独立安全策略开关");
            AddNavItem(navStack, "browser", "隐私隔离浏览器");
            AddNavItem(navStack, "apps", "高级引擎 & 进程监控");
            AddNavItem(navStack, "vault", "加密保险箱 & 阅后即焚");
            AddNavItem(navStack, "audit", "内核参数 & 审计日志");
            sideDock.Children.Add(navStack);

            sidebar.Child = sideDock;
            Grid.SetColumn(sidebar, 0);
            root.Children.Add(sidebar);

            // Right Main Area
            DockPanel rightDock = new DockPanel();

            // Top Drive Switcher + Policy Status Bar
            Border topBar = new Border
            {
                Background = UiTheme.BgSidebar,
                BorderBrush = UiTheme.BorderSubtle,
                BorderThickness = new Thickness(0, 0, 0, 1),
                Padding = new Thickness(22, 10, 22, 10)
            };

            StackPanel topStack = new StackPanel();

            // Row 1: Storage Drive Bar (Directly fixes C:\ lock-in!)
            DockPanel driveBar = new DockPanel { Margin = new Thickness(0, 0, 0, 6) };

            StackPanel driveBtns = new StackPanel { Orientation = Orientation.Horizontal };
            List<DriveInfo> fixedDrives = _orch.GetFixedDrives();
            for (int i = 0; i < fixedDrives.Count; i++)
            {
                DriveInfo di = fixedDrives[i];
                string driveLetter = di.Name;
                string label = string.Format("切到 {0} ({1:F0}G可用)",
                    driveLetter.TrimEnd('\\'),
                    di.AvailableFreeSpace / (1024.0 * 1024.0 * 1024.0));
                Button drvBtn = UiTheme.CreateActionButton(label, UiTheme.AccentCyan, false);
                drvBtn.Padding = new Thickness(10, 4, 10, 4);
                drvBtn.FontSize = 11.5;
                drvBtn.Margin = new Thickness(6, 0, 0, 0);
                drvBtn.Click += delegate
                {
                    SwitchStorageRoot(Path.Combine(driveLetter, "ZeroBox"));
                };
                driveBtns.Children.Add(drvBtn);
            }

            Button customDirBtn = UiTheme.CreateActionButton("自定义文件夹", UiTheme.AccentPurple, false);
            customDirBtn.Padding = new Thickness(10, 4, 10, 4);
            customDirBtn.FontSize = 11.5;
            customDirBtn.Margin = new Thickness(6, 0, 0, 0);
            customDirBtn.Click += OnChooseCustomStorageDir;
            driveBtns.Children.Add(customDirBtn);

            Button openDirBtn = UiTheme.CreateActionButton("打开目录", UiTheme.BorderSubtle, false);
            openDirBtn.Padding = new Thickness(10, 4, 10, 4);
            openDirBtn.FontSize = 11.5;
            openDirBtn.Margin = new Thickness(6, 0, 0, 0);
            openDirBtn.Click += delegate
            {
                try { Process.Start("explorer.exe", _orch.DataRoot); } catch { }
            };
            driveBtns.Children.Add(openDirBtn);

            DockPanel.SetDock(driveBtns, Dock.Right);
            driveBar.Children.Add(driveBtns);

            _storagePathText = new TextBlock
            {
                Foreground = UiTheme.AccentEmerald,
                FontSize = 12.5,
                FontWeight = FontWeights.Bold,
                VerticalAlignment = VerticalAlignment.Center
            };
            UpdateStoragePathText();
            driveBar.Children.Add(_storagePathText);
            topStack.Children.Add(driveBar);

            // Row 2: Live Switch Summary
            _statusBarText = new TextBlock
            {
                Foreground = UiTheme.TextSecondary,
                FontSize = 11.5
            };
            UpdateStatusBarText();
            topStack.Children.Add(_statusBarText);

            topBar.Child = topStack;
            DockPanel.SetDock(topBar, Dock.Top);
            rightDock.Children.Add(topBar);

            // Content Host
            _contentHost = new Grid { Margin = new Thickness(22, 16, 22, 16) };
            rightDock.Children.Add(_contentHost);

            Grid.SetColumn(rightDock, 1);
            root.Children.Add(rightDock);

            Content = root;

            // Build all 6 pages
            _pages["workspace"] = BuildWorkspacePage();
            _pages["switches"] = BuildSwitchesPage();
            _pages["browser"] = BuildBrowserPage();
            _pages["apps"] = BuildAdvancedAppsPage();
            _pages["vault"] = BuildVaultPage();
            _pages["audit"] = BuildAuditPage();
        }

        private void AddNavItem(StackPanel parent, string key, string label)
        {
            Button btn = UiTheme.CreateActionButton(label, UiTheme.BorderSubtle, false);
            btn.HorizontalContentAlignment = HorizontalAlignment.Left;
            btn.Margin = new Thickness(0, 0, 0, 8);
            btn.Click += delegate { SwitchPage(key); };
            _navButtons[key] = btn;
            parent.Children.Add(btn);
        }

        private void SwitchPage(string key)
        {
            _contentHost.Children.Clear();
            if (_pages.ContainsKey(key))
            {
                _contentHost.Children.Add(_pages[key]);
            }
            foreach (KeyValuePair<string, Button> kv in _navButtons)
            {
                bool active = kv.Key == key;
                kv.Value.Foreground = active ? UiTheme.AccentCyan : UiTheme.TextSecondary;
            }
            if (key == "workspace")
            {
                RefreshKernelStatusUI();
                RefreshInstalledAppsList();
            }
            if (key == "apps") RefreshSessionList();
            if (key == "browser") UpdateBrowserPolicySummary();
            if (key == "audit") RefreshAuditList();
        }

        private void UpdateStoragePathText()
        {
            if (_storagePathText == null) return;
            _storagePathText.Text = "沙盒存储磁盘：" + _orch.GetCurrentDriveFreeText();
        }

        private void UpdateStatusBarText()
        {
            if (_statusBarText == null) return;
            SandboxPolicy p = _orch.Policy;
            _statusBarText.Text = string.Format(
                "当前沙盒 [{0}]  |  严格全隔离: {1}  ·  阅后即焚: {2}  ·  退出即清空: {3}  ·  物理断网: {4}  ·  剪贴板隔离: {5}  ·  防截屏: {6}",
                p.ActiveBoxName,
                p.StrictHostIsolation ? "ON" : "OFF",
                p.BurnAfterReading ? "ON" : "OFF",
                p.WipeOnExit ? "ON" : "OFF",
                p.NetworkAirGap ? "ON" : "OFF",
                p.ClipboardIsolation ? "ON" : "OFF",
                p.AntiCapture ? "ON" : "OFF");
        }

        // ==================== PAGE 1: FULL SANDBOX WORKSPACE (PLAYGROUND + APP INSTALLER) ====================
        private FrameworkElement BuildWorkspacePage()
        {
            DockPanel page = new DockPanel();

            StackPanel topArea = new StackPanel();
            topArea.Children.Add(UiTheme.CreateSectionTitle("沙盒虚拟空间（自由安装任意软件 · 打开各种工具 · 完全隔绝宿主系统）", null));

            // 1. Kernel Virtualization Readiness Banner
            StackPanel bannerContent = new StackPanel();
            DockPanel bannerTop = new DockPanel();

            StackPanel bannerBtns = new StackPanel { Orientation = Orientation.Horizontal };
            _installKernelBtn = UiTheme.CreateActionButton("一键安装全功能虚拟化内核 (Sandboxie-Plus)", UiTheme.AccentCyan, true);
            _installKernelBtn.Margin = new Thickness(0, 0, 8, 0);
            _installKernelBtn.Click += delegate
            {
                _orch.Sandboxie.LaunchKernelDriverInstaller(delegate(string lvl, string msg) { _orch.Log(lvl, "INSTALL", msg); });
            };
            bannerBtns.Children.Add(_installKernelBtn);

            Button recheckBtn = UiTheme.CreateActionButton("重新检测内核", UiTheme.AccentEmerald, false);
            recheckBtn.Click += delegate
            {
                RefreshKernelStatusUI();
                if (_orch.Sandboxie.IsAvailable())
                {
                    _orch.Sandboxie.SyncBoxConfiguration(_orch.Policy.ActiveBoxName, _orch.SandboxesRoot, _orch.Policy,
                        delegate(string lvl, string msg) { _orch.Log(lvl, "SANDBOXIE", msg); });
                    RefreshInstalledAppsList();
                    MessageBox.Show(this, "检测到 Sandboxie-Plus 全功能虚拟化内核已就绪！\n现在可以在 " + _orch.SandboxesRoot + " 中自由安装和运行任意软件了！", "内核就绪", MessageBoxButton.OK, MessageBoxImage.Information);
                }
            };
            bannerBtns.Children.Add(recheckBtn);
            DockPanel.SetDock(bannerBtns, Dock.Right);
            bannerTop.Children.Add(bannerBtns);

            StackPanel bannerText = new StackPanel { Margin = new Thickness(0, 0, 12, 0) };
            _kernelStatusTitle = new TextBlock { FontSize = 14, FontWeight = FontWeights.Bold };
            _kernelStatusDesc = new TextBlock { Foreground = UiTheme.TextSecondary, FontSize = 12, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 3, 0, 0) };
            bannerText.Children.Add(_kernelStatusTitle);
            bannerText.Children.Add(_kernelStatusDesc);
            bannerTop.Children.Add(bannerText);

            bannerContent.Children.Add(bannerTop);
            _kernelBannerBorder = UiTheme.CreateCard(bannerContent, new Thickness(0, 4, 0, 12));
            topArea.Children.Add(_kernelBannerBorder);

            // 2. Sandbox Box Selector & Full Toolbox Dock
            StackPanel dockCard = new StackPanel();

            // Box Selector Row
            DockPanel boxRow = new DockPanel { Margin = new Thickness(0, 0, 0, 12) };
            StackPanel boxLeft = new StackPanel { Orientation = Orientation.Horizontal };
            boxLeft.Children.Add(new TextBlock
            {
                Text = "当前隔离空间：",
                Foreground = UiTheme.TextSecondary,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 8, 0)
            });

            _boxSelectorCombo = new ComboBox { Width = 230, FontSize = 13 };
            _boxSelectorCombo.Items.Add("ZeroBox_Main");
            _boxSelectorCombo.Items.Add("ZeroBox_Hazard");
            _boxSelectorCombo.Items.Add("ZeroBox_Work");
            _boxSelectorCombo.SelectedItem = _orch.Policy.ActiveBoxName;
            if (_boxSelectorCombo.SelectedIndex < 0) _boxSelectorCombo.SelectedIndex = 0;
            _boxSelectorCombo.SelectionChanged += delegate
            {
                if (_boxSelectorCombo.SelectedItem != null)
                {
                    _orch.Policy.ActiveBoxName = _boxSelectorCombo.SelectedItem.ToString();
                    _orch.SavePolicy();
                    UpdateStatusBarText();
                    RefreshInstalledAppsList();
                }
            };
            boxLeft.Children.Add(_boxSelectorCombo);
            boxRow.Children.Add(boxLeft);

            Button wipeBoxBtn = UiTheme.CreateActionButton("清空当前沙盒虚拟盘", UiTheme.AccentCrimson, false);
            wipeBoxBtn.Click += OnWipeCurrentBoxClicked;
            DockPanel.SetDock(wipeBoxBtn, Dock.Right);
            boxRow.Children.Add(wipeBoxBtn);
            dockCard.Children.Add(boxRow);

            // Big Quick-Action Sandbox Playground Buttons
            WrapPanel toolbox = new WrapPanel();

            Button btnInstallPkg = UiTheme.CreateActionButton("安装软件包 (.exe / .msi) 到沙盒", UiTheme.AccentCyan, true);
            btnInstallPkg.Margin = new Thickness(0, 0, 10, 8);
            btnInstallPkg.Click += OnInstallPackageIntoSandbox;
            toolbox.Children.Add(btnInstallPkg);

            Button btnBrowser = UiTheme.CreateActionButton("打开沙盒浏览器", UiTheme.AccentEmerald, true);
            btnBrowser.Margin = new Thickness(0, 0, 10, 8);
            btnBrowser.Click += delegate { LaunchBrowserSafe(_orch.Policy.BrowserHomeUrl); };
            toolbox.Children.Add(btnBrowser);

            Button btnExplorer = UiTheme.CreateActionButton("打开沙盒文件管理器", UiTheme.AccentPurple, false);
            btnExplorer.Margin = new Thickness(0, 0, 10, 8);
            btnExplorer.Click += delegate
            {
                try
                {
                    if (_orch.Sandboxie.IsAvailable())
                    {
                        SandboxSession s = _orch.Sandboxie.LaunchSandboxedExplorer(
                            _orch.SandboxesRoot, _orch.Policy.ActiveBoxName, _orch.Policy,
                            delegate(string lvl, string msg) { _orch.Log(lvl, "SANDBOXIE", msg); });
                        _orch.Sessions.Insert(0, s);
                        RefreshSessionList();
                    }
                    else
                    {
                        LaunchInsideActiveSandbox(@"C:\Windows\explorer.exe", "/separate");
                    }
                }
                catch (Exception ex)
                {
                    MessageBox.Show(this, ex.Message, "沙盒文件管理器提示", MessageBoxButton.OK, MessageBoxImage.Warning);
                }
            };
            toolbox.Children.Add(btnExplorer);

            Button btnTerminal = UiTheme.CreateActionButton("打开沙盒终端 (PowerShell)", UiTheme.BorderSubtle, false);
            btnTerminal.Margin = new Thickness(0, 0, 10, 8);
            btnTerminal.Click += delegate { LaunchInsideActiveSandbox(@"C:\Windows\System32\WindowsPowerShell\v1.0\powershell.exe", ""); };
            toolbox.Children.Add(btnTerminal);

            Button btnVerifyIso = UiTheme.CreateActionButton("一键验证真隔离", UiTheme.AccentEmerald, false);
            btnVerifyIso.Margin = new Thickness(0, 0, 10, 8);
            btnVerifyIso.Click += delegate
            {
                string report = _orch.Sandboxie.RunLiveIsolationProof(
                    _orch.SandboxesRoot, _orch.Policy.ActiveBoxName, _orch.Policy,
                    delegate(string lvl, string msg) { _orch.Log(lvl, "VERIFY", msg); });
                MessageBox.Show(this, report, "ZeroBox 内核真隔离实测报告", MessageBoxButton.OK, MessageBoxImage.Information);
            };
            toolbox.Children.Add(btnVerifyIso);

            Button btnOpenVirtualDisk = UiTheme.CreateActionButton("查看沙盒虚拟磁盘", UiTheme.AccentAmber, false);
            btnOpenVirtualDisk.Margin = new Thickness(0, 0, 10, 8);
            btnOpenVirtualDisk.Click += delegate
            {
                string boxDir = Path.Combine(_orch.SandboxesRoot, _orch.Policy.ActiveBoxName);
                if (!Directory.Exists(boxDir)) Directory.CreateDirectory(boxDir);
                Process.Start("explorer.exe", boxDir);
            };
            toolbox.Children.Add(btnOpenVirtualDisk);

            dockCard.Children.Add(toolbox);
            topArea.Children.Add(UiTheme.CreateCard(dockCard));

            DockPanel.SetDock(topArea, Dock.Top);
            page.Children.Add(topArea);

            // 3. Installed Software Inside Sandbox Drawer
            DockPanel installedPanel = new DockPanel();
            DockPanel installedHeader = new DockPanel { Margin = new Thickness(0, 0, 0, 10) };

            StackPanel instBtns = new StackPanel { Orientation = Orientation.Horizontal };
            Button runInstalledBtn = UiTheme.CreateActionButton("启动选中沙盒软件", UiTheme.AccentCyan, true);
            runInstalledBtn.Margin = new Thickness(0, 0, 8, 0);
            runInstalledBtn.Click += OnLaunchSelectedInstalledApp;
            instBtns.Children.Add(runInstalledBtn);

            Button rescanBtn = UiTheme.CreateActionButton("刷新已装软件列表", UiTheme.BorderSubtle, false);
            rescanBtn.Click += delegate { RefreshInstalledAppsList(); };
            instBtns.Children.Add(rescanBtn);
            DockPanel.SetDock(instBtns, Dock.Right);
            installedHeader.Children.Add(instBtns);

            installedHeader.Children.Add(new TextBlock
            {
                Text = "沙盒内已安装的软件（支持直接拖拽任意 .exe / .msi 安装包到窗口安装）",
                Foreground = UiTheme.TextPrimary,
                FontSize = 14,
                FontWeight = FontWeights.Bold,
                VerticalAlignment = VerticalAlignment.Center
            });
            DockPanel.SetDock(installedHeader, Dock.Top);
            installedPanel.Children.Add(installedHeader);

            _installedAppsList = new ListBox
            {
                Background = UiTheme.BgInput,
                Foreground = UiTheme.TextPrimary,
                BorderBrush = UiTheme.BorderSubtle,
                BorderThickness = new Thickness(1),
                FontFamily = new FontFamily("Segoe UI, Microsoft YaHei UI"),
                FontSize = 13
            };
            _installedAppsList.MouseDoubleClick += delegate { OnLaunchSelectedInstalledApp(null, null); };
            installedPanel.Children.Add(_installedAppsList);

            page.Children.Add(UiTheme.CreateCard(installedPanel, new Thickness(0)));
            return page;
        }

        private void RefreshKernelStatusUI()
        {
            if (_kernelStatusTitle == null) return;
            bool sbieReady = _orch.Sandboxie.IsAvailable();
            if (sbieReady)
            {
                _kernelBannerBorder.BorderBrush = UiTheme.AccentEmerald;
                _kernelStatusTitle.Text = "全功能系统级虚拟化内核已就绪（Sandboxie-Plus 驱动已接管）";
                _kernelStatusTitle.Foreground = UiTheme.AccentEmerald;
                _kernelStatusDesc.Text = string.Format(
                    "虚拟磁盘位置：{0}\\{1} | 支持自由安装任意 .exe / .msi 软件、打开浏览器与文件管理器，窗口带青色隔离边框，与真机完全隔离！",
                    _orch.SandboxesRoot, _orch.Policy.ActiveBoxName);
                _installKernelBtn.Visibility = Visibility.Collapsed;
            }
            else
            {
                _kernelBannerBorder.BorderBrush = UiTheme.AccentAmber;
                _kernelStatusTitle.Text = "提示：安装开源系统级虚拟化内核后，即可在沙盒内自由安装任意 .exe / .msi 软件包！";
                _kernelStatusTitle.Foreground = UiTheme.AccentAmber;
                _kernelStatusDesc.Text =
                    "当前是 Windows 11 家庭版，未检测到 Sandboxie-Plus 驱动内核。隔离浏览器、加密保险箱、AppContainer 已可直接使用；点击右侧按钮一键安装开源内核，即可在 D 盘沙盒里任意装软件、随便造！";
                _installKernelBtn.Visibility = Visibility.Visible;
            }
        }

        private void RefreshInstalledAppsList()
        {
            if (_installedAppsList == null) return;
            _installedAppsCache = _orch.ScanInstalledApps();
            _installedAppsList.Items.Clear();

            if (_installedAppsCache.Count == 0)
            {
                _installedAppsList.Items.Add("（当前沙盒内还没有已安装的软件 — 点击上方「安装软件包 (.exe / .msi) 到沙盒」或直接把安装包拖进窗口即可安装！）");
                return;
            }

            for (int i = 0; i < _installedAppsCache.Count; i++)
            {
                InstalledSandboxApp app = _installedAppsCache[i];
                _installedAppsList.Items.Add(string.Format("[{0}]  {1}   →   {2}",
                    app.SourceKind, app.Name, app.VirtualLaunchPath));
            }
        }

        // ==================== PAGE 2: INDEPENDENT POLICY SWITCHES ====================
        private FrameworkElement BuildSwitchesPage()
        {
            ScrollViewer sv = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
            StackPanel stack = new StackPanel();
            stack.Children.Add(UiTheme.CreateSectionTitle("独立安全策略开关（非锁定，全部实时联动内核）", null));

            StackPanel switchPanel = new StackPanel();

            switchPanel.Children.Add(CreatePolicyToggleRow(
                "严格宿主机读写全隔离 (Strict Host Read/Write Isolation)",
                "开启后：通过内核 ClosedFilePath 规则彻底禁止沙盒内程序【读取或写入】你真实电脑的桌面、文档、下载、图片、浏览器密码数据与整个 D 盘，实现真正的黑盒完全隔开！",
                _orch.Policy.StrictHostIsolation,
                "#00E5FF",
                out _strictIsoStatusHint,
                delegate(bool val)
                {
                    _orch.Policy.StrictHostIsolation = val;
                    _orch.SavePolicy();
                    _strictIsoStatusHint.Text = val ? "已开启：真实桌面/文档/下载/D盘对沙盒完全不可见" : "已关闭：沙盒仅拦截写入，仍可只读宿主机文件";
                    _strictIsoStatusHint.Foreground = val ? UiTheme.AccentCyan : UiTheme.TextMuted;
                    _orch.Log("WARN", "POLICY", "独立开关 [严格宿主机读写全隔离] -> " + (val ? "ON" : "OFF"));
                    UpdateStatusBarText();
                }));

            switchPanel.Children.Add(CreatePolicyToggleRow(
                "阅后即焚 (Burn After Reading)",
                "开启后：打开加密保险箱里的私密笔记或文件后，关闭即自动 3-Pass 彻底粉碎；关闭后：可反复阅读保留密文。",
                _orch.Policy.BurnAfterReading,
                "#F59E0B",
                out _burnStatusHint,
                delegate(bool val)
                {
                    _orch.Policy.BurnAfterReading = val;
                    _orch.SavePolicy();
                    _burnStatusHint.Text = val ? "已开启：查看保险箱内容后立即永久粉碎" : "已关闭：查看后保留加密数据";
                    _burnStatusHint.Foreground = val ? UiTheme.AccentAmber : UiTheme.TextMuted;
                    _orch.Log("INFO", "POLICY", "独立开关 [阅后即焚] -> " + (val ? "ON" : "OFF"));
                    UpdateStatusBarText();
                }));

            switchPanel.Children.Add(CreatePolicyToggleRow(
                "退出即清空 (Wipe On Exit)",
                "开启后：退出沙盒或关闭 ZeroBox 时自动清空虚拟磁盘、已装软件与浏览器痕迹；关闭后：你在沙盒里装好的软件和数据会保留在 D 盘供下次直接打开！",
                _orch.Policy.WipeOnExit,
                "#EF4444",
                out _wipeStatusHint,
                delegate(bool val)
                {
                    _orch.Policy.WipeOnExit = val;
                    _orch.SavePolicy();
                    _wipeStatusHint.Text = val ? "已开启：退出时自动清空沙盒与浏览器痕迹" : "已关闭：退出时保留沙盒里已装软件与数据";
                    _wipeStatusHint.Foreground = val ? UiTheme.AccentCrimson : UiTheme.TextMuted;
                    _orch.Log("INFO", "POLICY", "独立开关 [退出即清空] -> " + (val ? "ON" : "OFF"));
                    UpdateStatusBarText();
                    UpdateBrowserPolicySummary();
                }));

            switchPanel.Children.Add(CreatePolicyToggleRow(
                "物理断网隔离 (Network Air-Gap)",
                "开启后：内核驱动直接拦截沙盒内所有联网请求（ClosedFilePath=InternetAccessDevices），隔离浏览器同步断网，测毒/防泄密零外联。",
                _orch.Policy.NetworkAirGap,
                "#00E5FF",
                out _airGapStatusHint,
                delegate(bool val)
                {
                    _orch.Policy.NetworkAirGap = val;
                    _orch.SavePolicy();
                    _airGapStatusHint.Text = val ? "已开启：沙盒内部完全断网 (Air-Gap)" : "已关闭：允许沙盒内正常联网";
                    _airGapStatusHint.Foreground = val ? UiTheme.AccentCyan : UiTheme.TextMuted;
                    _orch.Log("WARN", "POLICY", "独立开关 [物理断网隔离] -> " + (val ? "ON" : "OFF"));
                    UpdateStatusBarText();
                    UpdateBrowserPolicySummary();
                }));

            switchPanel.Children.Add(CreatePolicyToggleRow(
                "剪贴板与跨边界防逃逸 (Clipboard Isolation)",
                "开启后：禁止沙盒程序读写宿主机剪贴板（OpenClipboard=n / JobObject UILimit），彻底防止剪贴板窃密。",
                _orch.Policy.ClipboardIsolation,
                "#10B981",
                out _clipStatusHint,
                delegate(bool val)
                {
                    _orch.Policy.ClipboardIsolation = val;
                    _orch.SavePolicy();
                    _clipStatusHint.Text = val ? "已开启：阻断沙盒与宿主机剪贴板互通" : "已关闭：允许剪贴板互通";
                    _clipStatusHint.Foreground = val ? UiTheme.AccentEmerald : UiTheme.TextMuted;
                    _orch.Log("INFO", "POLICY", "独立开关 [剪贴板防逃逸] -> " + (val ? "ON" : "OFF"));
                    UpdateStatusBarText();
                }));

            switchPanel.Children.Add(CreatePolicyToggleRow(
                "防截屏 / 防录屏保护盾 (Anti-Capture Shield)",
                "开启后：调用 Windows SetWindowDisplayAffinity(WDA_EXCLUDEFROMCAPTURE)，阻止第三方录屏/截屏工具捕获 ZeroBox 界面。",
                _orch.Policy.AntiCapture,
                "#8B5CF6",
                out _captureStatusHint,
                delegate(bool val)
                {
                    _orch.Policy.AntiCapture = val;
                    _orch.SavePolicy();
                    ApplyAntiCaptureAffinity();
                    _captureStatusHint.Text = val ? "已开启：ZeroBox 窗口已隐藏于截屏/录屏之外" : "已关闭：允许正常截屏";
                    _captureStatusHint.Foreground = val ? UiTheme.AccentPurple : UiTheme.TextMuted;
                    _orch.Log("INFO", "POLICY", "独立开关 [防截屏保护盾] -> " + (val ? "ON" : "OFF"));
                    UpdateStatusBarText();
                }));

            stack.Children.Add(UiTheme.CreateCard(switchPanel));
            sv.Content = stack;
            return sv;
        }

        private Border CreatePolicyToggleRow(
            string title,
            string desc,
            bool initial,
            string activeColorHex,
            out TextBlock hintOut,
            Action<bool> onChanged)
        {
            Border row = new Border
            {
                Background = UiTheme.BgInput,
                BorderBrush = UiTheme.BorderSubtle,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(14, 10, 14, 10),
                Margin = new Thickness(0, 0, 0, 8)
            };

            DockPanel dp = new DockPanel();
            ToggleButton toggle = UiTheme.CreatePillSwitch(initial, activeColorHex);
            DockPanel.SetDock(toggle, Dock.Right);
            dp.Children.Add(toggle);

            StackPanel left = new StackPanel { Margin = new Thickness(0, 0, 16, 0) };
            left.Children.Add(new TextBlock { Text = title, Foreground = UiTheme.TextPrimary, FontSize = 13.5, FontWeight = FontWeights.SemiBold });
            left.Children.Add(new TextBlock { Text = desc, Foreground = UiTheme.TextSecondary, FontSize = 11.5, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 2) });

            TextBlock hint = new TextBlock
            {
                Text = initial ? "当前状态：已开启 (ON)" : "当前状态：已关闭 (OFF)",
                Foreground = initial ? UiTheme.BrushFromHex(activeColorHex) : UiTheme.TextMuted,
                FontSize = 11,
                FontWeight = FontWeights.SemiBold
            };
            left.Children.Add(hint);
            hintOut = hint;

            dp.Children.Add(left);
            row.Child = dp;

            toggle.Checked += delegate { onChanged(true); };
            toggle.Unchecked += delegate { onChanged(false); };
            return row;
        }

        // ==================== PAGE 3: ISOLATED BROWSER ====================
        private FrameworkElement BuildBrowserPage()
        {
            StackPanel stack = new StackPanel();
            stack.Children.Add(UiTheme.CreateSectionTitle("隐私隔离浏览器（已彻底修复闪退，支持内核沙盒 & 独立配置双模式）", null));

            BrowserSandboxEngine.BrowserInfo detected = _orch.BrowserSandbox.DetectBrowser();
            StackPanel cardContent = new StackPanel();

            string browserStatus = detected != null
                ? string.Format("已自动识别内核：{0} ({1})", detected.Name, detected.ExecutablePath)
                : "未检测到 Edge / Chrome / Brave，请先安装任一 Chromium 浏览器。";

            cardContent.Children.Add(new TextBlock
            {
                Text = browserStatus,
                Foreground = detected != null ? UiTheme.AccentEmerald : UiTheme.AccentCrimson,
                FontSize = 13,
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(0, 0, 0, 10)
            });

            _browserPolicySummary = new TextBlock
            {
                Foreground = UiTheme.TextSecondary,
                FontSize = 12.5,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 14)
            };
            UpdateBrowserPolicySummary();
            cardContent.Children.Add(_browserPolicySummary);

            DockPanel urlRow = new DockPanel { Margin = new Thickness(0, 0, 0, 12) };
            TextBlock urlLbl = new TextBlock { Text = "起始网址：", Foreground = UiTheme.TextSecondary, VerticalAlignment = VerticalAlignment.Center, Width = 80 };
            DockPanel.SetDock(urlLbl, Dock.Left);
            urlRow.Children.Add(urlLbl);
            _browserUrlBox = UiTheme.CreateDarkTextBox(_orch.Policy.BrowserHomeUrl, false);
            urlRow.Children.Add(_browserUrlBox);
            cardContent.Children.Add(urlRow);

            WrapPanel actions = new WrapPanel();
            Button launchBtn = UiTheme.CreateActionButton("立即启动隔离浏览器窗口", UiTheme.AccentCyan, true);
            launchBtn.Margin = new Thickness(0, 0, 10, 6);
            launchBtn.Click += delegate
            {
                _orch.Policy.BrowserHomeUrl = _browserUrlBox.Text;
                _orch.SavePolicy();
                LaunchBrowserSafe(_browserUrlBox.Text);
            };
            actions.Children.Add(launchBtn);

            Button bingBtn = UiTheme.CreateActionButton("必应搜索 (cn.bing.com)", UiTheme.BorderSubtle, false);
            bingBtn.Margin = new Thickness(0, 0, 8, 6);
            bingBtn.Click += delegate
            {
                _browserUrlBox.Text = "https://cn.bing.com";
                LaunchBrowserSafe("https://cn.bing.com");
            };
            actions.Children.Add(bingBtn);

            Button wipeBrwBtn = UiTheme.CreateActionButton("清空隔离浏览器缓存与 Cookie", UiTheme.AccentCrimson, false);
            wipeBrwBtn.Margin = new Thickness(0, 0, 8, 6);
            wipeBrwBtn.Click += delegate
            {
                CryptoVaultEngine.SecureShredDirectory(_orch.BrowserSessionsRoot);
                Directory.CreateDirectory(_orch.BrowserSessionsRoot);
                _orch.Log("WARN", "BROWSER", "已 3-Pass 彻底粉碎全部隔离浏览器配置与缓存目录。");
                MessageBox.Show(this, "隔离浏览器全部临时数据与 Cookie 已清空！（如浏览器正在打开，请先关闭窗口后再点一次）", "清理完成", MessageBoxButton.OK, MessageBoxImage.Information);
            };
            actions.Children.Add(wipeBrwBtn);

            cardContent.Children.Add(actions);
            stack.Children.Add(UiTheme.CreateCard(cardContent));

            return stack;
        }

        private void UpdateBrowserPolicySummary()
        {
            if (_browserPolicySummary == null) return;
            string mode = _orch.Sandboxie.IsAvailable()
                ? "全功能内核沙盒模式（浏览器所有下载与缓存均重定向至 " + _orch.SandboxesRoot + "，零污染宿主机）"
                : "独立隔离配置模式（数据存储于 " + _orch.BrowserSessionsRoot + "，与日常主浏览器彻底分离）";

            _browserPolicySummary.Text = string.Format(
                "• 运行模式：{0}\n" +
                "• 退出即清空 = {1}（{2}）\n" +
                "• 物理断网隔离 = {3}（{4}）",
                mode,
                _orch.Policy.WipeOnExit ? "已开启" : "已关闭",
                _orch.Policy.WipeOnExit ? "退出 ZeroBox 时自动粉碎全部浏览器配置和缓存" : "保留独立隔离配置（可保留沙盒内登录态，但依然与主浏览器隔绝）",
                _orch.Policy.NetworkAirGap ? "已开启" : "已关闭",
                _orch.Policy.NetworkAirGap ? "已彻底拦截外部网络连接" : "允许正常访问互联网");
        }

        // ==================== PAGE 4: ADVANCED ENGINE & MONITOR ====================
        private FrameworkElement BuildAdvancedAppsPage()
        {
            DockPanel page = new DockPanel();

            StackPanel top = new StackPanel();
            top.Children.Add(UiTheme.CreateSectionTitle("高级引擎选择 & 实时沙盒会话监控", null));

            StackPanel form = new StackPanel();

            StackPanel engineRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 10) };
            engineRow.Children.Add(new TextBlock { Text = "隔离引擎：", Foreground = UiTheme.TextSecondary, VerticalAlignment = VerticalAlignment.Center, Width = 82 });
            _engineCombo = new ComboBox { Width = 390, FontSize = 13 };
            _engineCombo.Items.Add("Sandboxie-Plus 全功能内核沙盒（支持安装任意软件 · 强烈推荐）");
            _engineCombo.Items.Add("AppContainer + JobObject（轻量化免驱动单进程隔离）");
            _engineCombo.Items.Add("Windows Sandbox (.wsb)（Hyper-V 微虚拟机 · 需专业版）");
            _engineCombo.SelectedIndex = _orch.Policy.PreferredEngine;
            _engineCombo.SelectionChanged += delegate
            {
                if (_engineCombo.SelectedIndex >= 0)
                {
                    _orch.Policy.PreferredEngine = _engineCombo.SelectedIndex;
                    _orch.SavePolicy();
                }
            };
            engineRow.Children.Add(_engineCombo);
            form.Children.Add(engineRow);

            DockPanel exeRow = new DockPanel { Margin = new Thickness(0, 0, 0, 10) };
            TextBlock exeLbl = new TextBlock { Text = "程序/安装包：", Foreground = UiTheme.TextSecondary, VerticalAlignment = VerticalAlignment.Center, Width = 82 };
            DockPanel.SetDock(exeLbl, Dock.Left);
            exeRow.Children.Add(exeLbl);

            Button browseBtn = UiTheme.CreateActionButton("浏览 .exe / .msi", UiTheme.AccentCyan, false);
            browseBtn.Margin = new Thickness(8, 0, 0, 0);
            browseBtn.Click += delegate { BrowseAndFillExe(); };
            DockPanel.SetDock(browseBtn, Dock.Right);
            exeRow.Children.Add(browseBtn);

            _exePathBox = UiTheme.CreateDarkTextBox(@"C:\Windows\System32\notepad.exe", false);
            exeRow.Children.Add(_exePathBox);
            form.Children.Add(exeRow);

            DockPanel argsRow = new DockPanel { Margin = new Thickness(0, 0, 0, 12) };
            TextBlock argsLbl = new TextBlock { Text = "启动参数：", Foreground = UiTheme.TextSecondary, VerticalAlignment = VerticalAlignment.Center, Width = 82 };
            DockPanel.SetDock(argsLbl, Dock.Left);
            argsRow.Children.Add(argsLbl);
            _exeArgsBox = UiTheme.CreateDarkTextBox("", false);
            argsRow.Children.Add(_exeArgsBox);
            form.Children.Add(argsRow);

            WrapPanel btnRow = new WrapPanel();
            Button launchBtn = UiTheme.CreateActionButton("投入沙盒运行", UiTheme.AccentCyan, true);
            launchBtn.Margin = new Thickness(0, 0, 10, 0);
            launchBtn.Click += delegate { LaunchAppSafe(_exePathBox.Text, _exeArgsBox.Text); };
            btnRow.Children.Add(launchBtn);

            form.Children.Add(btnRow);
            top.Children.Add(UiTheme.CreateCard(form));
            DockPanel.SetDock(top, Dock.Top);
            page.Children.Add(top);

            // Live Sessions
            DockPanel listWrap = new DockPanel();
            DockPanel listHeader = new DockPanel { Margin = new Thickness(0, 0, 0, 10) };

            StackPanel listActions = new StackPanel { Orientation = Orientation.Horizontal };
            Button killSelBtn = UiTheme.CreateActionButton("终止选中会话", UiTheme.AccentAmber, false);
            killSelBtn.Margin = new Thickness(0, 0, 8, 0);
            killSelBtn.Click += OnTerminateSelectedSession;

            Button wipeSelBtn = UiTheme.CreateActionButton("强制销毁并粉碎", UiTheme.AccentCrimson, false);
            wipeSelBtn.Click += OnWipeSelectedSession;

            listActions.Children.Add(killSelBtn);
            listActions.Children.Add(wipeSelBtn);
            DockPanel.SetDock(listActions, Dock.Right);
            listHeader.Children.Add(listActions);

            listHeader.Children.Add(new TextBlock
            {
                Text = "实时沙盒会话监控",
                Foreground = UiTheme.TextPrimary,
                FontSize = 14,
                FontWeight = FontWeights.Bold,
                VerticalAlignment = VerticalAlignment.Center
            });
            DockPanel.SetDock(listHeader, Dock.Top);
            listWrap.Children.Add(listHeader);

            _sessionList = new ListBox
            {
                Background = UiTheme.BgInput,
                Foreground = UiTheme.TextPrimary,
                BorderBrush = UiTheme.BorderSubtle,
                BorderThickness = new Thickness(1),
                FontFamily = new FontFamily("Consolas, Microsoft YaHei UI"),
                FontSize = 12.5
            };
            listWrap.Children.Add(_sessionList);

            page.Children.Add(UiTheme.CreateCard(listWrap, new Thickness(0)));
            return page;
        }

        // ==================== PAGE 5: CRYPTO VAULT ====================
        private FrameworkElement BuildVaultPage()
        {
            ScrollViewer sv = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
            StackPanel stack = new StackPanel();
            stack.Children.Add(UiTheme.CreateSectionTitle("AES-256 加密保险箱 & 阅后即焚（存储在所选沙盒磁盘中）", null));

            StackPanel lockBox = new StackPanel();
            _vaultStatusText = new TextBlock
            {
                Text = _orch.Vault.IsInitialized
                    ? "保险箱已锁定 — 请输入主密码解锁"
                    : "首次使用 — 请设置保险箱主密码（至少 4 位字符）",
                Foreground = UiTheme.AccentAmber,
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(0, 0, 0, 8)
            };
            lockBox.Children.Add(_vaultStatusText);

            StackPanel passRow = new StackPanel { Orientation = Orientation.Horizontal };
            _vaultPassBox = new PasswordBox
            {
                Width = 280,
                Background = UiTheme.BgInput,
                Foreground = UiTheme.TextPrimary,
                BorderBrush = UiTheme.BorderSubtle,
                Padding = new Thickness(10, 7, 10, 7),
                FontSize = 13
            };
            passRow.Children.Add(_vaultPassBox);

            _vaultUnlockBtn = UiTheme.CreateActionButton("解锁 / 初始化", UiTheme.AccentCyan, true);
            _vaultUnlockBtn.Margin = new Thickness(10, 0, 8, 0);
            _vaultUnlockBtn.Click += OnUnlockVaultClicked;
            passRow.Children.Add(_vaultUnlockBtn);

            _vaultLockBtn = UiTheme.CreateActionButton("立即上锁", UiTheme.BorderSubtle, false);
            _vaultLockBtn.IsEnabled = false;
            _vaultLockBtn.Click += OnLockVaultClicked;
            passRow.Children.Add(_vaultLockBtn);

            lockBox.Children.Add(passRow);
            stack.Children.Add(UiTheme.CreateCard(lockBox));

            _vaultUnlockedPanel = new StackPanel { Visibility = Visibility.Collapsed };

            Grid createGrid = new Grid();
            createGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            createGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(14) });
            createGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(290) });

            StackPanel noteForm = new StackPanel();
            noteForm.Children.Add(new TextBlock { Text = "新建加密私密笔记", Foreground = UiTheme.AccentCyan, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 0, 0, 8) });
            _noteTitleBox = UiTheme.CreateDarkTextBox("机密备忘录", false);
            _noteTitleBox.Margin = new Thickness(0, 0, 0, 6);
            noteForm.Children.Add(_noteTitleBox);

            _noteBodyBox = UiTheme.CreateDarkTextBox("", true);
            _noteBodyBox.Height = 76;
            _noteBodyBox.Margin = new Thickness(0, 0, 0, 8);
            noteForm.Children.Add(_noteBodyBox);

            Button saveNoteBtn = UiTheme.CreateActionButton("AES-256 加密存入保险箱", UiTheme.AccentEmerald, true);
            saveNoteBtn.HorizontalAlignment = HorizontalAlignment.Left;
            saveNoteBtn.Click += OnSaveNoteClicked;
            noteForm.Children.Add(saveNoteBtn);

            Border noteCard = UiTheme.CreateCard(noteForm, new Thickness(0, 0, 0, 12));
            Grid.SetColumn(noteCard, 0);
            createGrid.Children.Add(noteCard);

            StackPanel fileForm = new StackPanel();
            fileForm.Children.Add(new TextBlock { Text = "加密导入本地文件", Foreground = UiTheme.AccentPurple, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 0, 0, 8) });
            fileForm.Children.Add(new TextBlock
            {
                Text = "将任意文档/图片/压缩包加密封存至保险箱，可选自动 3-Pass 粉碎原文件。",
                Foreground = UiTheme.TextSecondary,
                FontSize = 11.5,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 10)
            });
            _shredOrigCheck = new CheckBox
            {
                Content = "加密导入后立即 3-Pass 粉碎原文件",
                Foreground = UiTheme.AccentAmber,
                Margin = new Thickness(0, 0, 0, 12)
            };
            fileForm.Children.Add(_shredOrigCheck);

            Button importFileBtn = UiTheme.CreateActionButton("选择文件加密导入", UiTheme.AccentPurple, true);
            importFileBtn.Click += OnImportFileClicked;
            fileForm.Children.Add(importFileBtn);

            Border fileCard = UiTheme.CreateCard(fileForm, new Thickness(0, 0, 0, 12));
            Grid.SetColumn(fileCard, 2);
            createGrid.Children.Add(fileCard);

            _vaultUnlockedPanel.Children.Add(createGrid);

            StackPanel itemsPanel = new StackPanel();
            DockPanel itemsHeader = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
            StackPanel itemBtns = new StackPanel { Orientation = Orientation.Horizontal };

            Button openItemBtn = UiTheme.CreateActionButton("解密查看", UiTheme.AccentCyan, true);
            openItemBtn.Margin = new Thickness(0, 0, 8, 0);
            openItemBtn.Click += OnOpenVaultItemClicked;

            Button shredItemBtn = UiTheme.CreateActionButton("3-Pass 彻底粉碎", UiTheme.AccentCrimson, false);
            shredItemBtn.Click += OnShredVaultItemClicked;

            itemBtns.Children.Add(openItemBtn);
            itemBtns.Children.Add(shredItemBtn);
            DockPanel.SetDock(itemBtns, Dock.Right);
            itemsHeader.Children.Add(itemBtns);

            itemsHeader.Children.Add(new TextBlock
            {
                Text = "保险箱加密条目（受【阅后即焚】独立开关控制）",
                Foreground = UiTheme.TextPrimary,
                FontWeight = FontWeights.Bold,
                VerticalAlignment = VerticalAlignment.Center
            });
            itemsPanel.Children.Add(itemsHeader);

            _vaultListBox = new ListBox
            {
                Height = 200,
                Background = UiTheme.BgInput,
                Foreground = UiTheme.TextPrimary,
                BorderBrush = UiTheme.BorderSubtle,
                FontFamily = new FontFamily("Consolas, Microsoft YaHei UI"),
                FontSize = 12.5
            };
            itemsPanel.Children.Add(_vaultListBox);

            _vaultUnlockedPanel.Children.Add(UiTheme.CreateCard(itemsPanel));
            stack.Children.Add(_vaultUnlockedPanel);

            sv.Content = stack;
            return sv;
        }

        // ==================== PAGE 6: AUDIT ====================
        private FrameworkElement BuildAuditPage()
        {
            DockPanel page = new DockPanel();

            StackPanel top = new StackPanel();
            top.Children.Add(UiTheme.CreateSectionTitle("内核配额参数与安全审计日志", null));

            StackPanel quotaPanel = new StackPanel();
            WrapPanel quotaRow = new WrapPanel { Margin = new Thickness(0, 0, 0, 6) };

            quotaRow.Children.Add(new TextBlock { Text = "内存上限 (MB)：", Foreground = UiTheme.TextSecondary, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 6, 0) });
            _memLimitBox = UiTheme.CreateDarkTextBox(_orch.Policy.MemoryLimitMB.ToString(), false);
            _memLimitBox.Width = 90;
            _memLimitBox.Margin = new Thickness(0, 0, 18, 0);
            quotaRow.Children.Add(_memLimitBox);

            quotaRow.Children.Add(new TextBlock { Text = "最大子进程数：", Foreground = UiTheme.TextSecondary, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 6, 0) });
            _maxProcBox = UiTheme.CreateDarkTextBox(_orch.Policy.MaxChildProcesses.ToString(), false);
            _maxProcBox.Width = 70;
            _maxProcBox.Margin = new Thickness(0, 0, 18, 0);
            quotaRow.Children.Add(_maxProcBox);

            Button saveQuotaBtn = UiTheme.CreateActionButton("保存配额", UiTheme.AccentEmerald, true);
            saveQuotaBtn.Click += delegate
            {
                int mem, procs;
                if (int.TryParse(_memLimitBox.Text, out mem) && mem >= 256 && mem <= 32768)
                    _orch.Policy.MemoryLimitMB = mem;
                if (int.TryParse(_maxProcBox.Text, out procs) && procs >= 4 && procs <= 512)
                    _orch.Policy.MaxChildProcesses = procs;
                _orch.SavePolicy();
                _orch.Log("OK", "POLICY", string.Format("内核配额已更新：Memory={0}MB, MaxProcesses={1}", _orch.Policy.MemoryLimitMB, _orch.Policy.MaxChildProcesses));
            };
            quotaRow.Children.Add(saveQuotaBtn);

            Button showSbieIniBtn = UiTheme.CreateActionButton("查看 Sandboxie 配置预览", UiTheme.AccentCyan, false);
            showSbieIniBtn.Margin = new Thickness(10, 0, 0, 0);
            showSbieIniBtn.Click += delegate
            {
                string snippet = _orch.Sandboxie.GetRecommendedIniSnippet(_orch.SandboxesRoot, _orch.Policy.ActiveBoxName, _orch.Policy.NetworkAirGap);
                MessageBox.Show(this, snippet, "当前 ZeroBox Sandboxie-Plus 内核配置", MessageBoxButton.OK, MessageBoxImage.Information);
            };
            quotaRow.Children.Add(showSbieIniBtn);

            quotaPanel.Children.Add(quotaRow);
            top.Children.Add(UiTheme.CreateCard(quotaPanel));
            DockPanel.SetDock(top, Dock.Top);
            page.Children.Add(top);

            _auditListBox = new ListBox
            {
                Background = UiTheme.BgInput,
                Foreground = UiTheme.TextSecondary,
                BorderBrush = UiTheme.BorderSubtle,
                FontFamily = new FontFamily("Consolas, Microsoft YaHei UI"),
                FontSize = 12
            };
            page.Children.Add(UiTheme.CreateCard(_auditListBox, new Thickness(0)));
            return page;
        }

        // ==================== ACTIONS ====================
        private void SwitchStorageRoot(string newPath)
        {
            try
            {
                _orch.ChangeStorageRoot(newPath);
                UpdateStoragePathText();
                RefreshKernelStatusUI();
                RefreshInstalledAppsList();
                UpdateBrowserPolicySummary();
                MessageBox.Show(this, "沙盒存储根目录已成功切换至：\n" + _orch.DataRoot + "\n\n后续安装的沙盒软件、虚拟磁盘与浏览器数据都将存放在此处！", "磁盘切换成功", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (UnauthorizedAccessException)
            {
                MessageBoxResult r = MessageBox.Show(this,
                    "Windows 11 默认限制普通程序直接在磁盘根目录创建文件夹：\n" + newPath + "\n\n" +
                    "是否请求一次管理员授权，自动创建该目录并授权给你当前账户？（只需授权这一次，之后随时自由切换！）",
                    "需要一次性目录创建授权",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Question);
                if (r == MessageBoxResult.Yes)
                {
                    if (_orch.TryCreateDirectoryElevated(newPath))
                    {
                        _orch.ChangeStorageRoot(newPath);
                        UpdateStoragePathText();
                        RefreshKernelStatusUI();
                        RefreshInstalledAppsList();
                        UpdateBrowserPolicySummary();
                        MessageBox.Show(this, "授权成功！沙盒根目录已切换至：\n" + _orch.DataRoot, "磁盘切换成功", MessageBoxButton.OK, MessageBoxImage.Information);
                    }
                    else
                    {
                        MessageBox.Show(this, "未能获得目录写入权限。你也可以点「自定义文件夹」选择 D 盘中已有的任意个人文件夹！", "切换提示", MessageBoxButton.OK, MessageBoxImage.Warning);
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "切换目录失败：" + ex.Message, "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void OnChooseCustomStorageDir(object sender, RoutedEventArgs e)
        {
            using (System.Windows.Forms.FolderBrowserDialog fbd = new System.Windows.Forms.FolderBrowserDialog())
            {
                fbd.Description = "选择 ZeroBox 沙盒磁盘存储目录（可任意选择 D盘/E盘/移动硬盘等）";
                fbd.SelectedPath = _orch.DataRoot;
                if (fbd.ShowDialog() == System.Windows.Forms.DialogResult.OK && !string.IsNullOrWhiteSpace(fbd.SelectedPath))
                {
                    SwitchStorageRoot(fbd.SelectedPath);
                }
            }
        }

        private void OnWindowFileDrop(object sender, DragEventArgs e)
        {
            if (!e.Data.GetDataPresent(DataFormats.FileDrop)) return;
            string[] files = (string[])e.Data.GetData(DataFormats.FileDrop);
            if (files == null || files.Length == 0) return;

            string file = files[0];
            MessageBoxResult r = MessageBox.Show(this,
                string.Format("检测到拖入文件：\n{0}\n\n是否立即将其投入沙盒 [{1}] 中安装 / 运行？", file, _orch.Policy.ActiveBoxName),
                "拖放投入沙盒",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);
            if (r == MessageBoxResult.Yes)
            {
                LaunchInsideActiveSandbox(file, "");
            }
        }

        private void OnInstallPackageIntoSandbox(object sender, RoutedEventArgs e)
        {
            OpenFileDialog dlg = new OpenFileDialog();
            dlg.Filter = "安装包与程序 (*.exe;*.msi;*.bat;*.cmd)|*.exe;*.msi;*.bat;*.cmd|所有文件 (*.*)|*.*";
            dlg.Title = "选择要安装到沙盒内的软件包 (.exe / .msi)";
            if (dlg.ShowDialog(this) != true) return;
            LaunchInsideActiveSandbox(dlg.FileName, "");
        }

        private void OnLaunchSelectedInstalledApp(object sender, RoutedEventArgs e)
        {
            int idx = _installedAppsList.SelectedIndex;
            if (idx < 0 || idx >= _installedAppsCache.Count) return;
            InstalledSandboxApp app = _installedAppsCache[idx];
            LaunchInsideActiveSandbox(app.VirtualLaunchPath, "");
        }

        private void OnWipeCurrentBoxClicked(object sender, RoutedEventArgs e)
        {
            MessageBoxResult r = MessageBox.Show(this,
                string.Format("确认清空当前沙盒 [{0}] 的全部虚拟磁盘与已装软件吗？（不影响宿主机）", _orch.Policy.ActiveBoxName),
                "清空当前沙盒",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning);
            if (r != MessageBoxResult.Yes) return;

            if (_orch.Sandboxie.IsAvailable())
            {
                _orch.Sandboxie.TerminateAndWipeBox(_orch.Policy.ActiveBoxName, true,
                    delegate(string lvl, string msg) { _orch.Log(lvl, "SANDBOXIE", msg); });
            }
            string boxDir = Path.Combine(_orch.SandboxesRoot, _orch.Policy.ActiveBoxName);
            CryptoVaultEngine.SecureShredDirectory(boxDir);
            RefreshInstalledAppsList();
            MessageBox.Show(this, "沙盒 [" + _orch.Policy.ActiveBoxName + "] 已彻底清空！", "清空完成", MessageBoxButton.OK, MessageBoxImage.Information);
        }

        private void LaunchInsideActiveSandbox(string targetPath, string args)
        {
            try
            {
                if (_orch.Sandboxie.IsAvailable())
                {
                    _orch.Policy.PreferredEngine = (int)SandboxEngineType.SandboxiePlus;
                    SandboxSession s = _orch.LaunchApplication(targetPath, args);
                    RefreshSessionList();
                }
                else
                {
                    MessageBoxResult r = MessageBox.Show(this,
                        "在沙盒内自由安装软件、打开文件管理器与任意工具需要安装开源系统级虚拟化内核（Sandboxie-Plus）。\n\n" +
                        "是否现在一键自动安装？（安装后立即支持 D 盘独立虚拟磁盘 + 任意装软件 + 与宿主机 100% 隔离）",
                        "需要系统级虚拟化内核",
                        MessageBoxButton.YesNo,
                        MessageBoxImage.Information);
                    if (r == MessageBoxResult.Yes)
                    {
                        _orch.Sandboxie.LaunchKernelDriverInstaller(delegate(string lvl, string msg) { _orch.Log(lvl, "INSTALL", msg); });
                    }
                }
            }
            catch (Exception ex)
            {
                _orch.Log("ALERT", "LAUNCH", ex.Message);
                MessageBox.Show(this, ex.Message, "沙盒启动提示", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        private void ApplyAntiCaptureAffinity()
        {
            try
            {
                WindowInteropHelper helper = new WindowInteropHelper(this);
                if (helper.Handle == IntPtr.Zero) return;
                uint mode = _orch.Policy.AntiCapture ? Win32Native.WDA_EXCLUDEFROMCAPTURE : Win32Native.WDA_NONE;
                if (!Win32Native.SetWindowDisplayAffinity(helper.Handle, mode) && _orch.Policy.AntiCapture)
                {
                    Win32Native.SetWindowDisplayAffinity(helper.Handle, Win32Native.WDA_MONITOR);
                }
            }
            catch { }
        }

        private void BrowseAndFillExe()
        {
            OpenFileDialog dlg = new OpenFileDialog();
            dlg.Filter = "程序与安装包 (*.exe;*.msi)|*.exe;*.msi|所有文件 (*.*)|*.*";
            dlg.Title = "选择要投入 ZeroBox 沙盒运行的程序";
            if (dlg.ShowDialog(this) == true)
            {
                _exePathBox.Text = dlg.FileName;
            }
        }

        private void LaunchAppSafe(string exePath, string args)
        {
            try
            {
                _orch.LaunchApplication(exePath, args);
                RefreshSessionList();
            }
            catch (Exception ex)
            {
                _orch.Log("ALERT", "LAUNCH", ex.Message);
                MessageBox.Show(this, ex.Message, "沙盒启动提示", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        private void LaunchBrowserSafe(string url)
        {
            try
            {
                _orch.LaunchBrowser(url);
                RefreshSessionList();
            }
            catch (Exception ex)
            {
                _orch.Log("ALERT", "BROWSER", ex.Message);
                MessageBox.Show(this, ex.Message, "隔离浏览器启动失败", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        private void RefreshSessionList()
        {
            if (_sessionList == null) return;
            int selectedIdx = _sessionList.SelectedIndex;
            _sessionList.Items.Clear();
            for (int i = 0; i < _orch.Sessions.Count; i++)
            {
                SandboxSession s = _orch.Sessions[i];
                string line = string.Format("[{0}] {1,-22} | {2,-24} | PID:{3,-6} | {4,-9} | {5} | {6}",
                    s.SessionId, s.DisplayName, s.EngineLabel, s.ProcessId, s.MemoryText, s.NetworkBadge, s.Status);
                _sessionList.Items.Add(line);
            }
            if (selectedIdx >= 0 && selectedIdx < _sessionList.Items.Count)
                _sessionList.SelectedIndex = selectedIdx;
        }

        private void OnTerminateSelectedSession(object sender, RoutedEventArgs e)
        {
            int idx = _sessionList.SelectedIndex;
            if (idx < 0 || idx >= _orch.Sessions.Count) return;
            _orch.TerminateSession(_orch.Sessions[idx], false);
            RefreshSessionList();
        }

        private void OnWipeSelectedSession(object sender, RoutedEventArgs e)
        {
            int idx = _sessionList.SelectedIndex;
            if (idx < 0 || idx >= _orch.Sessions.Count) return;
            _orch.TerminateSession(_orch.Sessions[idx], true);
            RefreshSessionList();
        }

        private void OnUnlockVaultClicked(object sender, RoutedEventArgs e)
        {
            string pass = _vaultPassBox.Password;
            if (_orch.Vault.UnlockOrInitialize(pass))
            {
                _vaultPassBox.Password = "";
                _vaultStatusText.Text = "保险箱已解锁（存储于 " + _orch.VaultRoot + " · AES-256 认证加密）";
                _vaultStatusText.Foreground = UiTheme.AccentEmerald;
                _vaultUnlockedPanel.Visibility = Visibility.Visible;
                _vaultUnlockBtn.IsEnabled = false;
                _vaultLockBtn.IsEnabled = true;
                _orch.Log("OK", "VAULT", "AES-256 加密保险箱已解锁。");
                RefreshVaultList();
            }
            else
            {
                MessageBox.Show(this, "主密码错误（首次初始化至少 4 位字符）。", "解锁失败", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        private void OnLockVaultClicked(object sender, RoutedEventArgs e)
        {
            _orch.Vault.Lock();
            _vaultStatusText.Text = "保险箱已安全上锁";
            _vaultStatusText.Foreground = UiTheme.AccentAmber;
            _vaultUnlockedPanel.Visibility = Visibility.Collapsed;
            _vaultUnlockBtn.IsEnabled = true;
            _vaultLockBtn.IsEnabled = false;
            _vaultListBox.Items.Clear();
            _orch.Log("INFO", "VAULT", "加密保险箱已锁定。");
        }

        private void OnSaveNoteClicked(object sender, RoutedEventArgs e)
        {
            try
            {
                VaultItemMeta meta = _orch.Vault.AddEncryptedNote(_noteTitleBox.Text, _noteBodyBox.Text);
                _noteBodyBox.Text = "";
                _orch.Log("OK", "VAULT", "加密笔记已写入保险箱: " + meta.Name);
                RefreshVaultList();
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, "加密保存失败", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void OnImportFileClicked(object sender, RoutedEventArgs e)
        {
            OpenFileDialog dlg = new OpenFileDialog();
            dlg.Title = "选择要加密存入 ZeroBox 保险箱的文件";
            if (dlg.ShowDialog(this) != true) return;
            try
            {
                bool shredOrig = _shredOrigCheck.IsChecked == true;
                VaultItemMeta meta = _orch.Vault.ImportEncryptedFile(dlg.FileName, shredOrig);
                _orch.Log("OK", "VAULT", string.Format("文件已加密导入: {0} (粉碎原文件={1})", meta.Name, shredOrig));
                RefreshVaultList();
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, "导入失败", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void OnOpenVaultItemClicked(object sender, RoutedEventArgs e)
        {
            List<VaultItemMeta> items = _orch.Vault.ListItems();
            int idx = _vaultListBox.SelectedIndex;
            if (idx < 0 || idx >= items.Count) return;

            VaultItemMeta meta = items[idx];
            bool burn = _orch.Policy.BurnAfterReading;
            if (burn)
            {
                MessageBoxResult r = MessageBox.Show(this,
                    string.Format("【阅后即焚】当前已开启！查看「{0}」后将立即 3-Pass 永久粉碎，不可恢复。是否继续？", meta.Name),
                    "阅后即焚确认", MessageBoxButton.YesNo, MessageBoxImage.Warning);
                if (r != MessageBoxResult.Yes) return;
            }

            try
            {
                if (meta.ItemType == "NOTE")
                {
                    string text = _orch.Vault.ReadEncryptedNote(meta.Id, burn);
                    if (burn) { _orch.Log("ALERT", "BURN", "阅后即焚已粉碎笔记: " + meta.Name); RefreshVaultList(); }
                    MessageBox.Show(this, text, "私密笔记：" + meta.Name + (burn ? " [已焚毁]" : ""), MessageBoxButton.OK, MessageBoxImage.Information);
                }
                else
                {
                    byte[] data = _orch.Vault.ReadVaultItemBytes(meta.Id, burn);
                    string tempFile = Path.Combine(_orch.TempViewRoot, Guid.NewGuid().ToString("N").Substring(0, 6) + "_" + meta.Name);
                    File.WriteAllBytes(tempFile, data);
                    if (burn) { _orch.Log("ALERT", "BURN", "阅后即焚已粉碎原密文: " + meta.Name); RefreshVaultList(); }
                    Process.Start(new ProcessStartInfo { FileName = tempFile, UseShellExecute = true });
                    MessageBox.Show(this, "文件已打开。阅读完毕后点【确定】立即 3-Pass 粉碎临时解密文件！", "安全清理", MessageBoxButton.OK, MessageBoxImage.Information);
                    CryptoVaultEngine.SecureShredFile(tempFile);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, "解密失败", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void OnShredVaultItemClicked(object sender, RoutedEventArgs e)
        {
            List<VaultItemMeta> items = _orch.Vault.ListItems();
            int idx = _vaultListBox.SelectedIndex;
            if (idx < 0 || idx >= items.Count) return;
            _orch.Vault.DeleteAndShredItem(items[idx].Id);
            RefreshVaultList();
        }

        private void RefreshVaultList()
        {
            if (_vaultListBox == null) return;
            _vaultListBox.Items.Clear();
            List<VaultItemMeta> items = _orch.Vault.ListItems();
            for (int i = 0; i < items.Count; i++)
            {
                VaultItemMeta m = items[i];
                _vaultListBox.Items.Add(string.Format("[{0}] {1,-28} | {2,-10} | {3}", m.ItemType, m.Name, m.SizeDisplay, m.CreatedAt));
            }
        }

        private void RefreshAuditList()
        {
            if (_auditListBox == null) return;
            _auditListBox.Items.Clear();
            for (int i = 0; i < _orch.AuditLogs.Count; i++)
            {
                AuditEntry e = _orch.AuditLogs[i];
                _auditListBox.Items.Add(string.Format("[{0}] [{1,-5}] [{2,-10}] {3}", e.Timestamp, e.Level, e.Source, e.Message));
            }
        }

        private void OnPanicNukeClicked(object sender, RoutedEventArgs e)
        {
            MessageBoxResult r = MessageBox.Show(this,
                "【核爆一键销毁】将立即强制终止全部沙盒进程并粉碎当前沙盒虚拟盘与浏览器痕迹（保留加密保险箱）！是否继续？",
                "核爆销毁确认", MessageBoxButton.YesNo, MessageBoxImage.Warning);
            if (r != MessageBoxResult.Yes) return;

            _orch.PanicNukeAll(false);
            RefreshSessionList();
            RefreshInstalledAppsList();
            RefreshAuditList();
            MessageBox.Show(this, "核爆销毁已完成！", "完成", MessageBoxButton.OK, MessageBoxImage.Information);
        }
    }
}
