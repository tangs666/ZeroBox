# Changelog — ZeroBox 零界沙盒迭代日志

所有重要版本演进与修复记录均在此归档。

---

## [v2.4.0] - 2026-12-16（当前最新推荐版）

### Android 端里程碑优化
- **新增智能沙盒状态检测与一键直达**：原桌面图标通过 `UserManager.getUserProfiles()` 实时探测已创建的沙盒工作资料，创建完成后自动变为绿色 **「直接进入 ZeroBox 隔离沙盒 →」**（`LauncherApps.startMainActivity`），彻底解决回到原图标显示“未创建”和重复点击报错的问题。
- **彻底修复 Android 12～16 / 三星 One UI 建盒提示「无法设置设备，请联系 IT 管理员」**：
  - 将 `ACTION_PROVISION_MANAGED_PROFILE` 改为严格遵循 AOSP 规范的 `ActivityResultContracts.StartActivityForResult`（确保 `ManagedProvisioning.getCallingPackage()` 非空），并移除破坏调用链的 `singleTask` 启动模式。
  - 完整实现并注册 Android 12+ 强制要求的 `GetProvisioningModeActivity` (`GET_PROVISIONING_MODE`) 与 `AdminPolicyComplianceActivity` (`ADMIN_POLICY_COMPLIANCE`)，并在 R8 规则中保留。
  - 优化 `ZeroBoxDeviceAdminReceiver` 移除后台 `startActivity` 冲突，消除三星 One UI 结尾闪过错误弹窗的问题。
- **全版本通用兼容**：支持 **Android 5.0 (API 21) ～ Android 15/16 (API 35)**，v1 + v2 双重签名，1.0 MB 轻量包全架构通用。

---

## [v2.1.0] - 2026-12-16

### Windows 端内核级真隔离突破
- **新增「严格宿主机读写全隔离」独立开关（默认开启）**：通过 Sandboxie-Plus 内核 `ClosedFilePath` 硬拦截规则，彻底禁止沙盒内程序读取或写入真实桌面、文档、下载、图片、视频、`.ssh`、Chrome/Edge 真实浏览器密码目录及整个 `D:\` 盘；同步启用 `BoxNameTitle=y`、`BlockFakeInput=y`、`BorderColor=#00E5FF,ttl,6`。
- **新增安装包自动安全投递**：当严格读写隔离开启时，拖入或选择的宿主机安装包（位于 `D:\` 或下载目录）自动投递至沙盒内部虚拟路径 `C:\ZeroBox_Drop\` 运行，做到“能随便装软件，但对真机文件完全不可见”。
- **修复 Windows 11 磁盘根目录权限拒绝**：切换至 `D:\ZeroBox` 时若根目录受系统 ACL 限制，自动通过 PowerShell `-EncodedCommand` 请求一次 UAC 授权建目录并赋予当前用户完全控制权限。
- **修复内核沙盒内 Edge/Chrome 浏览器无法弹出**：为沙盒内浏览器分配独立虚拟配置目录 `--user-data-dir="C:\ZeroBox_BrowserProfile"`，既保护真机浏览器密码目录不被触碰，又确保秒开网页。
- **修复沙盒文件管理器跳回真机问题**：改用 `explorer.exe /separate,C:\ZeroBox_Drop` 强制在沙盒内拉起独立青框资源管理器。
- **新增「一键验证真隔离」实时实测引擎**：一键检测沙盒偷读真实桌面、偷读 D 盘与篡改 `C:\Windows` 的内核拦截结果。

### Android 端通用化升级
- 全面对齐 Windows v2.1「沙盒游乐场」布局，新增「一键验证真隔离」与 FileProvider 安全本地 APK 投递安装。
- `minSdk` 降至 `21`（Android 5.0）、`targetSdk` 升至 `35`（Android 15/16），`CryptoVaultManager` 新增 API 21–25 自动 `PBKDF2WithHmacSHA1` 回退。

---

## [v2.0.0] - 2026-12-16

### Windows 端全面重构为「沙盒游乐场」
- **支持自由切换存储磁盘**：顶部新增全盘符一键切换栏（自动识别 C:/D:/E:... 剩余空间）与自定义文件夹选择器，告别 C 盘绑定。
- **深度整合 Sandboxie-Plus 全功能虚拟化内核**：新增一键安装开源驱动按钮、多沙盒切换（`ZeroBox_Main` / `ZeroBox_Hazard` / `ZeroBox_Work`）、拖拽 `.exe / .msi` 安装软件、`FakeAdminRights` 模拟管理员安装、以及**沙盒内已装软件自动扫描启动墙**。
- **修复隔离隐私浏览器闪退与误清问题**：移除导致 Chromium 启动崩溃的冲突 JobObject UI/内存限制及过早轮询清理逻辑。

---

## [v1.0.0] - 2026-12-16

### 初始双端架构发布
- **Windows 端**：实现零依赖单文件 C# WPF 桌面端，集成 Windows 原生 `AppContainer + JobObject`、Hyper-V `Windows Sandbox (.wsb)`、`Sandboxie-Plus` CLI 探测、独立隔离浏览器、AES-256-CBC + HMAC-SHA256 加密保险箱与 3-Pass 文件粉碎机。
- **Android 端**：实现 Kotlin + Jetpack Compose 免 Root 系统级工作资料沙盒、`ZeroBoxAirGapVpnService` 本地黑洞断网防火墙、隔离 WebView 浏览器与 AES-256-GCM 加密保险箱。
- **双端统一策略**：所有敏感功能（阅后即焚、退出即清空、物理断网、剪贴板隔离、防截屏）全部采用独立开关设计（`shared/policy_schema.json`）。
