<div align="center">

# ZeroBox

**Cross-Platform System-Level Isolation Sandbox Suite · Windows PC + Android (No Root)**

[简体中文](README.md) · **English**

[![Release](https://img.shields.io/badge/Release-v2.4.0-00E5FF?style=for-the-badge&logo=github)](../../releases/latest)
[![Windows](https://img.shields.io/badge/Windows-10%20%2F%2011%20x64-10B981?style=for-the-badge&logo=windows)](../../releases/latest)
[![Android](https://img.shields.io/badge/Android-5.0%20~%2016%20(No%20Root)-8B5CF6?style=for-the-badge&logo=android)](../../releases/latest)
[![Crypto](https://img.shields.io/badge/Vault-AES--256--GCM%20%2F%20HMAC-F59E0B?style=for-the-badge)]()
[![License](https://img.shields.io/badge/License-MIT-94A3B8?style=for-the-badge)](LICENSE)

*Install arbitrary software, test untrusted binaries/APKs, browse privately, and vault encrypted secrets inside a true OS-isolated environment—completely separated from your host system, with one-click total wipe.*

[Download Releases](../../releases) · [Highlights](#-why-zerobox) · [Architecture](#-system-level-architecture) · [Quick Start](#-quick-start) · [Changelog](CHANGELOG.md)

</div>

---

## ✨ Why ZeroBox?

Most "app cloners" and lightweight wrappers only isolate at the application layer and hardcode destructive behaviors. **ZeroBox** combines native Windows & Android kernel-level isolation mechanisms inspired by proven open-source security projects:

- **True OS-Level Isolation (Not a Toy Wrapper)**:
  - **Windows**: Tri-engine orchestration combining **Sandboxie-Plus kernel driver (`SbieDrv`)** with `ClosedFilePath` strict host read/write blocking, native Win32 **AppContainer + JobObject**, and Hyper-V **Windows Sandbox (`.wsb`)**.
  - **Android (Zero Root Required)**: Uses official Android Enterprise **`DevicePolicyManager` Work Profile** (`User #10+`, `/data/user/10+`, SELinux-enforced separation) paired with a local loopback **`VpnService` Air-Gap Blackhole Firewall**.
- **100% Independent Security Policy Switches (Never Hard-Locked)**:
  - **Burn After Reading**, **Wipe On Exit**, **Network Air-Gap**, **Strict Host Read/Write Isolation**, **Clipboard Isolation**, and **Anti-Capture Shield** each have independent toggle switches—mix and match freely.
- **Full Sandbox Playground Experience**:
  - **Windows (`ZeroBox.exe`, 110 KB standalone)**: Switch sandbox storage to **any drive** (`D:\`, `E:\`, custom folder—never stuck on `C:\`), drag-and-drop `.exe` / `.msi` installers straight into the sandbox, auto-scan installed sandbox apps, launch isolated browser / Explorer (`/separate`) / PowerShell, and run **1-Click Live Isolation Proof**.
  - **Android (`ZeroBox-Android-v2.4.apk`, 1.0 MB universal)**: Compatible from **Android 5.0 (API 21) through Android 15/16 (API 35)** across all ABIs (tested on Samsung One UI), auto-detects existing Work Profiles for 1-tap direct entry, installs local APKs into the sandbox, freezes background apps to zero wakeups, and nukes the entire sandbox in 3 seconds without touching your main phone.

---

## 🏗 System-Level Architecture

```mermaid
flowchart TB
    subgraph Policy["ZeroBox Unified Policy Layer (shared/policy_schema.json)"]
        P1["Burn After Reading"]
        P2["Wipe On Exit"]
        P3["Network Air-Gap"]
        P4["Strict Host Read/Write & Clipboard Isolation"]
        P5["Anti-Capture Shield"]
    end

    subgraph Win["Windows Client (ZeroBox.exe · 110 KB Standalone)"]
        W1["Sandboxie-Plus Kernel Engine\nVirtual Disk on D:\\ZeroBox + ClosedFilePath Host Blocking"]
        W2["AppContainer + JobObject\nKernel SID Isolation + Atomic Process Tree Termination"]
        W3["Windows Sandbox (.wsb)\nHyper-V Disposable Micro-VM"]
        W4["Isolated Browser + AES-256-CBC/HMAC Vault + 3-Pass Shredder"]
    end

    subgraph Droid["Android Client (ZeroBox-Android.apk · 1.0 MB No-Root)"]
        A1["Work Profile Sandbox Engine\nLinux User #10+ / SELinux + APK Installer / One-Tap Freeze"]
        A2["ZeroBoxAirGapVpnService\nNo-Root Local TUN Blackhole Firewall"]
        A3["Isolated WebView Browser + AES-256-GCM Vault + 3-Pass Shredder"]
    end

    Policy --> Win
    Policy --> Droid
```

---

## 🛡 Security Boundary & Isolation Matrix

| Dimension | Windows Implementation | Android Implementation (No Root) | Independent Switch |
| :--- | :--- | :--- | :---: |
| **Arbitrary App Installation** | Virtual `C:` & virtual registry redirected to chosen drive (e.g. `D:\ZeroBox\Sandboxes`) with `FakeAdminRights` for `.exe` / `.msi` installers | Official `Work Profile` separate Linux UID & `/data/user/10+` filesystem for installing standalone APKs | ✅ |
| **Host Privacy Read-Blocking** | Kernel `ClosedFilePath` blocks reading host Desktop, Documents, Downloads, Pictures, `.ssh`, Chrome/Edge User Data, and host `D:\` | Android kernel & SELinux block Work Profile apps from reading personal photos, contacts, SMS, files, and accounts | ✅ |
| **Network Air-Gap** | Zero-capability AppContainer / `ClosedFilePath=InternetAccessDevices` / `.wsb` Networking Disabled | Local loopback `VpnService` routes `0.0.0.0/0` & `::/0` into a silent packet-drop blackhole | ✅ |
| **Clipboard & Input Guard** | `OpenClipboard=n` + `BlockFakeInput=y` + Win32 JobObject `UILIMIT_READ/WRITECLIPBOARD` | `DISALLOW_CROSS_PROFILE_COPY_PASTE` + `DISALLOW_SHARE_INTO_MANAGED_PROFILE` | ✅ |
| **Anti-Screenshot Shield** | `SetWindowDisplayAffinity(WDA_EXCLUDEFROMCAPTURE)` | `WindowManager.LayoutParams.FLAG_SECURE` | ✅ |
| **Encrypted Vault & Burn** | `PBKDF2-SHA256 (100k)` + `AES-256-CBC` + `HMAC-SHA256` + 3-Pass Shredder | Adaptive `PBKDF2` + `AES-256-GCM` + 3-Pass Shredder | ✅ |
| **Visual Indicator & Proof** | Glowing cyan border (`#00E5FF`) + `[#] [ZeroBox_Main]` title + **Live Isolation Proof** | Blue briefcase Work badge + **Live Isolation Proof** (`User #10+` & restriction audit) | ✅ |

---

## 🚀 Quick Start

Download ready-to-run binaries directly from **[GitHub Releases](../../releases/latest)**:

### 💻 Windows (`ZeroBox.exe`)
1. Download **`ZeroBox.exe`** (110 KB standalone, zero runtime dependencies, Windows 10/11).
2. Click **`切到 D:`** (or **Custom Folder**) in the top bar to place sandbox storage on any drive (automatically handles Windows 11 restricted drive root ACLs via one-time UAC).
3. Click **Install Full Virtualization Kernel (Sandboxie-Plus)** to unlock full `.exe` / `.msi` installation inside your virtual disk, drag-and-drop installers straight onto the window, launch the isolated browser/Explorer/PowerShell, and run **Live Isolation Proof**.

### 📱 Android (`ZeroBox-Android-v2.4.apk`, No Root)
1. Install **`ZeroBox-Android-v2.4.apk`** (universal ABI, **Android 5.0 API 21 – Android 15/16 API 35**, dual v1 + v2 signed).
2. Open ZeroBox and tap **Create No-Root Isolated Space** (`ACTION_PROVISION_MANAGED_PROFILE` with full Android 12–16 `GET_PROVISIONING_MODE` & `ADMIN_POLICY_COMPLIANCE` support).
3. Once created, the main ZeroBox icon automatically switches to a 1-tap **Enter ZeroBox Isolated Sandbox →** button (or open the blue-badged ZeroBox icon directly).
4. Install local APKs, freeze/unfreeze apps with zero background wakeups, toggle Air-Gap VPN, verify isolation live, or wipe the entire Work Profile cleanly in 3 seconds.
5. *OEM ROM Fallback*: On heavily customized ROMs where Dual Apps conflicts with native Work Profile provisioning, see [`android/activate-sandbox-adb.ps1`](android/activate-sandbox-adb.ps1) for 3-second no-root ADB activation.

---

## 🔧 Build From Source

GitHub Actions (`.github/workflows/build-release.yml`) automatically builds both Windows `.exe` and Android `.apk` on push.

```powershell
# Windows (uses built-in Windows .NET 4.8 csc.exe — zero dependencies)
.\windows\build.ps1
.\dist\ZeroBox_SelfTest.exe --self-test

# Android (portable self-contained JDK 17 + Gradle 8.7 + SDK 35 builder)
.\android\build-apk.ps1
```

---

## 🙏 Open-Source Acknowledgments

- [**sandboxie-plus/Sandboxie**](https://github.com/sandboxie-plus/Sandboxie) — Kernel-mode filesystem & registry virtualization engine
- [**PeterCxy/Shelter**](https://github.com/PeterCxy/Shelter) & **Oasis Feng / Insular** — No-root Android Work Profile sandboxing & app freezing
- [**M66B/NetGuard**](https://github.com/M66B/NetGuard) — No-root local loopback `VpnService` firewall pattern
- [**googlesamples/android-testdpc**](https://github.com/googlesamples/android-testdpc) — Android 12–16 Enterprise provisioning flow reference

---

## 📄 License

Licensed under the [MIT License](LICENSE). Intended strictly for legitimate security testing, privacy protection, and isolated development experiments.
