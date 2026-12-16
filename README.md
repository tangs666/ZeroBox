<div align="center">

# ZeroBox 零界沙盒

**跨端系统级真隔离沙盒工作台 · Windows PC + Android（免 Root）**

[![Release](https://img.shields.io/badge/Release-v2.4.0-00E5FF?style=for-the-badge&logo=github)](../../releases/latest)
[![Windows](https://img.shields.io/badge/Windows-10%20%2F%2011%20x64-10B981?style=for-the-badge&logo=windows)](../../releases/latest)
[![Android](https://img.shields.io/badge/Android-5.0%20~%2016%20(No%20Root)-8B5CF6?style=for-the-badge&logo=android)](../../releases/latest)
[![Crypto](https://img.shields.io/badge/Vault-AES--256--GCM%20%2F%20HMAC-F59E0B?style=for-the-badge)]()
[![License](https://img.shields.io/badge/License-MIT-94A3B8?style=for-the-badge)](LICENSE)

*「在里面随便安装软件、测试未知程序、无痕浏览网页、存放加密隐私——与宿主机完全隔绝，随时一键清空。」*

**简体中文** · [English](README_EN.md)

[快速下载 (Releases)](../../releases) · [核心特性](#-为什么选择-zerobox) · [架构设计](#-系统级隔离架构) · [使用指南](#-快速上手) · [迭代日志](CHANGELOG.md)

</div>

---

## ✨ 为什么选择 ZeroBox？

大多数“应用分身”或“简易沙盒”只是应用层壳子，既做不到真正的系统级读写隔离，也经常把敏感清理功能强制锁死。**ZeroBox 零界沙盒** 融合了 Windows 与 Android 原生内核隔离机制与 GitHub 顶级开源安全项目的成熟范式：

- **真正系统级隔离（非玩具壳）**：
  - **Windows 端**：内核驱动级虚拟化（Sandboxie-Plus `SbieDrv`）+ `ClosedFilePath` 宿主机读写全隔离 + Win32 `AppContainer` + `JobObject` + Hyper-V `Windows Sandbox (.wsb)` 三引擎协同。
  - **Android 端（全程免 Root）**：基于官方 Android Enterprise `DevicePolicyManager` 创建独立 Linux 用户空间（`User #10+` / `/data/user/10+` SELinux 隔离），叠加本地回环 `VpnService` 黑洞防火墙实现数据包级物理断网。
- **全策略独立开关（绝不强制锁定）**：
  - **阅后即焚 (`Burn After Reading`)**、**退出即清空 (`Wipe On Exit`)**、**物理断网 (`Network Air-Gap`)**、**严格宿主机读写隔离**、**剪贴板拦截**、**防截屏保护盾** 全部提供独立开关，按需自由组合。
- **开箱即用的游乐场体验**：
  - **Windows 端**：支持一键切换存储磁盘（D 盘/E 盘/自定义目录，告别 C 盘爆红）、直接拖拽 `.exe / .msi` 安装任意软件进沙盒、已装软件自动扫描启动墙、沙盒内独立浏览器/文件管理器/终端、**一键验证真隔离**。
  - **Android 端**：单包 1.0 MB，全架构兼容 **Android 5.0 (API 21) ～ Android 15/16 (API 35)**（适配三星 One UI 及主流安卓机型），一键创建/直达隔离沙盒、本地 APK 安装、一键冻结零后台唤醒、3 秒核爆销毁整个沙盒。

---

## 🏗 系统级隔离架构

```mermaid
flowchart TB
    subgraph Policy["ZeroBox 统一独立策略层 (shared/policy_schema.json)"]
        P1["阅后即焚\nBurn After Reading"]
        P2["退出即清空\nWipe On Exit"]
        P3["物理断网\nNetwork Air-Gap"]
        P4["严格读写/剪贴板隔离\nStrict Host Isolation"]
        P5["防截屏保护盾\nAnti-Capture"]
    end

    subgraph Win["Windows 客户端 (ZeroBox.exe · 110 KB 单文件)"]
        W1["Sandboxie-Plus 驱动引擎\n虚拟磁盘 D:\\ZeroBox + ClosedFilePath 禁读宿主"]
        W2["AppContainer + JobObject\n内核 SID 裁剪 + 进程树原子终止"]
        W3["Windows Sandbox (.wsb)\nHyper-V 一次性微虚拟机"]
        W4["沙盒隔离浏览器 + AES-256-CBC/HMAC 保险箱 + 3-Pass 粉碎机"]
    end

    subgraph Droid["Android 客户端 (ZeroBox-Android.apk · 1.0 MB 免 Root)"]
        A1["Work Profile 工作资料引擎\nLinux User #10+ / SELinux 隔离 + APK 安装/一键冻结"]
        A2["ZeroBoxAirGapVpnService\n免 Root 本地黑洞 TUN 数据包级断网"]
        A3["隔离 WebView 浏览器 + AES-256-GCM 保险箱 + 3-Pass 粉碎机"]
    end

    Policy --> Win
    Policy --> Droid
```

---

## 🛡 安全边界与隔离矩阵

| 安全维度 | Windows 端实现机制 | Android 端实现机制（免 Root） | 可独立开关 |
| :--- | :--- | :--- | :---: |
| **软件安装隔离** | 虚拟 `C:` 盘与虚拟注册表重定向至自定义磁盘（如 `D:\ZeroBox\Sandboxes`），支持 `FakeAdminRights` 模拟管理员安装 `.exe / .msi` | 官方 `Work Profile` 独立 Linux UID 与 `/data/user/10+` 文件系统，独立安装任意 APK | ✅ |
| **防偷读宿主机隐私** | 内核 `ClosedFilePath` 阻断沙盒读取真实桌面、文档、下载、图片、`.ssh`、Chrome/Edge 密码目录与整个 `D:\` 盘 | Android 内核 + SELinux 原生阻断工作资料读取主手机相册、联系人、短信、文件与账号 | ✅ |
| **物理断网 (Air-Gap)** | 剥离 AppContainer `internetClient` SID / `ClosedFilePath=InternetAccessDevices` / `.wsb` 禁用网卡 | 本地回环 `VpnService` 接管 `0.0.0.0/0` 与 `::/0` 路由并黑洞丢弃全部出站数据包 | ✅ |
| **剪贴板与防逃逸** | `OpenClipboard=n` + `BlockFakeInput=y` + Win32 JobObject `UILIMIT_READ/WRITECLIPBOARD` | `DISALLOW_CROSS_PROFILE_COPY_PASTE` + `DISALLOW_SHARE_INTO_MANAGED_PROFILE` | ✅ |
| **防截屏 / 防录屏** | `SetWindowDisplayAffinity(WDA_EXCLUDEFROMCAPTURE)` | `WindowManager.LayoutParams.FLAG_SECURE` | ✅ |
| **加密保险箱 & 阅后即焚** | `PBKDF2-SHA256 (100k)` + `AES-256-CBC` + `HMAC-SHA256` + 3-Pass 粉碎 | `PBKDF2 (SHA256/SHA1自适应)` + `AES-256-GCM` + 3-Pass 粉碎 | ✅ |
| **视觉防混淆 & 实测** | 青色发光窗口边框 + `[#] [ZeroBox_Main]` 标题标记 + **一键验证真隔离** | 蓝色公文包角标 + **一键验证真隔离**（实时检查 `User #10+` 与限制项） | ✅ |

---

## 🚀 快速上手

前往右侧 **[Releases 页面](../../releases/latest)** 直接下载最新成品即可使用，无需本地配置任何开发环境：

### 💻 Windows 电脑端 (`ZeroBox.exe`)
1. 下载最新 Release 中的 **`ZeroBox.exe`**，直接双击运行（仅 110 KB，免安装、零外部依赖，支持 Windows 10 / 11）。
2. **自由切换磁盘**：点击顶部 **「切到 D:」** 或 **「自定义文件夹」** 将沙盒存储根目录放到空间充足的磁盘（如 `D:\ZeroBox`，若盘符根目录受 Win11 权限限制，程序会自动弹窗一键 UAC 授权创建）。
3. **解锁全功能装软件**：点击首页 **「一键安装全功能虚拟化内核 (Sandboxie-Plus)」** 安装 GitHub 开源签名驱动后，即可：
   - 直接将任意 `.exe / .msi` 安装包**拖拽进 ZeroBox 窗口**或点击安装；
   - 点击 **「打开沙盒浏览器」**、**「打开沙盒文件管理器」**、**「打开沙盒终端」**；
   - 点击 **「一键验证真隔离」** 实时查看桌面/D 盘内核拦截与系统盘重定向实测报告。

### 📱 Android 手机端 (`ZeroBox-Android-v2.4.apk`，免 Root)
1. 下载最新 Release 中的 **`ZeroBox-Android-v2.4.apk`** 安装到手机（兼容 **Android 5.0 ～ Android 15/16**，全架构通用）。
2. 打开 ZeroBox → 在首页点击 **「一键创建免 Root 隔离空间」**，按系统向导确认完成。
3. 创建完成后，原图标会自动识别沙盒状态并切换为绿色 **「直接进入 ZeroBox 隔离沙盒 →」**（也可直接点击桌面带蓝色公文包角标的 ZeroBox 图标进入）。
4. 在沙盒内可随时：
   - 点 **「安装本地 APK」** 隔离测试任意软件；
   - 点 **「一键验证真隔离」** 核验 `User #10+` 独立用户空间与隔离策略；
   - 点 **「一键全部冻结」** 彻底杜绝后台自启；
   - 点红字 **「清空并销毁整个沙盒」**，3 秒钟彻底抹除整个隔离空间，完全不影响主手机数据。
5. *国产定制 ROM 备用方案*：若极少数魔改系统屏蔽了原生工作资料向导（或与「应用双开/手机分身」冲突），可先关闭系统双开，或连接电脑运行 [`android/activate-sandbox-adb.ps1`](android/activate-sandbox-adb.ps1) 免 Root 3 秒激活。

---

## 🔧 从源码自行构建

本仓库内置 [`.github/workflows/build-release.yml`](.github/workflows/build-release.yml)，Fork 或 Push 后 GitHub Actions 会自动编译 Windows EXE 与 Android 通用 APK。

### 本地编译 Windows 端（仅需 Windows 自带 .NET 4.8，零依赖）
```powershell
.\windows\build.ps1
.\dist\ZeroBox_SelfTest.exe --self-test
```

### 本地编译 Android 端（一键便携脚本，自动隔离到 `BuildTools` 不污染系统）
```powershell
.\android\build-apk.ps1
```

---

## 📁 项目结构

```text
ZeroBox/
├── .github/workflows/
│   └── build-release.yml          # GitHub Actions 双端自动编译流水线
├── shared/
│   └── policy_schema.json         # 双端 1:1 对齐的独立安全策略模型
├── windows/                       # Windows 原生 C# WPF + Win32 P/Invoke 工程
│   ├── build.ps1                  # 零依赖单文件编译脚本
│   ├── Program.cs                 # 主入口 + 5 项内核端到端自检套件
│   ├── Models/                    # SandboxPolicy / SandboxSession / InstalledSandboxApp
│   ├── Core/                      # Win32Native / AppContainer / WSB / Sandboxie / Browser / CryptoVault / Orchestrator
│   └── UI/                        # UiTheme / MainWindow（暗黑安全视觉 + 独立滑动开关 + 拖放安装）
├── android/                       # Android 原生 Kotlin + Jetpack Compose 工程 (API 21 ~ 35)
│   ├── build-apk.ps1              # 一键便携构建 & 签名校验脚本
│   ├── activate-sandbox-adb.ps1   # 国产 ROM 免 Root ADB 一键激活辅助脚本
│   └── app/src/main/java/com/zerobox/sandbox/
│       ├── MainActivity.kt        # startActivityForResult 规范调起 + FLAG_SECURE + 退出钩子
│       ├── core/                  # DeviceAdminReceiver / GetProvisioningMode / AdminPolicyCompliance / WorkProfile / AirGapVpn / CryptoVault
│       └── ui/                    # 沙盒游乐场 / 独立策略开关 / 隔离浏览器 / AES-256 加密保险箱
├── CHANGELOG.md                   # 完整版本迭代日志 (v1.0.0 -> v2.4.0)
└── LICENSE                        # MIT License
```

---

## 🙏 开源致谢与参考

ZeroBox 的系统级隔离架构深受以下优秀开源项目的启发与参考：
- [**sandboxie-plus/Sandboxie**](https://github.com/sandboxie-plus/Sandboxie) — Windows 驱动级沙盒重定向与 `SbieIni` / `Start.exe` 编程接口
- [**PeterCxy/Shelter**](https://github.com/PeterCxy/Shelter) & **Oasis Feng / Insular** — Android 免 Root Work Profile 隔离与冻结范式
- [**M66B/NetGuard**](https://github.com/M66B/NetGuard) — Android 免 Root 本地回环 `VpnService` 防火墙设计
- [**googlesamples/android-testdpc**](https://github.com/googlesamples/android-testdpc) — Android 12–16 Enterprise `GET_PROVISIONING_MODE` / `ADMIN_POLICY_COMPLIANCE` 标准工作流

---

## 📄 License

本项目基于 [MIT License](LICENSE) 开源。请仅用于合法的安全测试、隐私保护与开发实验场景。
