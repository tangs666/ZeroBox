<div align="center">

<img src="docs/images/hero-banner.svg" alt="ZeroBox Hero Banner" width="100%" />

<br/>

[简体中文](README.md) · **English**

[![Release](https://img.shields.io/badge/Release-v2.4.0-00E5FF?style=for-the-badge&logo=github)](../../releases/latest)
[![Windows](https://img.shields.io/badge/Windows-10%20%2F%2011%20x64-10B981?style=for-the-badge&logo=windows)](../../releases/latest)
[![Android](https://img.shields.io/badge/Android-5.0%20~%2016%20(No%20Root)-8B5CF6?style=for-the-badge&logo=android)](../../releases/latest)
[![Crypto](https://img.shields.io/badge/Vault-AES--256--GCM%20%2F%20HMAC-F59E0B?style=for-the-badge)]()
[![License](https://img.shields.io/badge/License-MIT-94A3B8?style=for-the-badge)](LICENSE)

*Install arbitrary software, test untrusted binaries/APKs, browse privately, and vault encrypted secrets inside a true OS-isolated environment—completely separated from your host system, with one-click total wipe.*

[📦 Download Releases](../../releases/latest) · [🖼 Visual Showcase](#-visual-showcase) · [🏗 Architecture](#-system-level-architecture) · [🚀 Quick Start](#-quick-start) · [📜 Changelog](CHANGELOG.md)

</div>

---

## 🖼 Visual Showcase

### 💻 Windows Desktop Client (`v2.1` · 110 KB Zero-Dependency Standalone EXE)

<table>
  <tr>
    <td width="50%" align="center">
      <img src="docs/images/windows-showcase.jpg" alt="ZeroBox Windows Showcase Render" width="100%" />
      <br/><sub><b>ZeroBox Windows Dark Security Console Concept</b></sub>
    </td>
    <td width="50%" align="center">
      <img src="docs/images/windows-real-ui.jpg" alt="ZeroBox Windows Live Screenshot" width="100%" />
      <br/><sub><b>Live Windows 11 Screenshot (Custom Drive D:\ZeroBox · 514 GB Free)</b></sub>
    </td>
  </tr>
</table>

### 📱 Android Mobile Client (`v2.4` · 1.0 MB No-Root · Android 5.0 – 16 Universal)

<div align="center">
  <img src="docs/images/android-showcase.svg" alt="ZeroBox Android Showcase" width="100%" />
  <br/><sub><b>Left: Sandbox Playground (User #10 Work Profile + Local APK Install + Live Isolation Proof) · Right: 6 Independent Policy Switches</b></sub>
</div>

---

## ✨ Why ZeroBox?

- **True OS-Level Isolation (Not a Toy Wrapper)**:
  - **Windows**: Tri-engine orchestration combining **Sandboxie-Plus kernel driver (`SbieDrv`)** with `ClosedFilePath` strict host read/write blocking, native Win32 **AppContainer + JobObject**, and Hyper-V **Windows Sandbox (`.wsb`)**.
  - **Android (Zero Root Required)**: Uses official Android Enterprise **`DevicePolicyManager` Work Profile** (`User #10+`, `/data/user/10+`, SELinux-enforced separation) paired with a local loopback **`VpnService` Air-Gap Blackhole Firewall**.
- **100% Independent Security Policy Switches (Never Hard-Locked)**:
  - **Burn After Reading**, **Wipe On Exit**, **Network Air-Gap**, **Strict Host Read/Write Isolation**, **Clipboard Isolation**, and **Anti-Capture Shield** each have independent toggle switches.
- **Full Sandbox Playground Experience**:
  - **Windows**: Switch sandbox storage to **any drive** (`D:\`, `E:\`, custom folder), drag-and-drop `.exe` / `.msi` installers straight into the sandbox, auto-scan installed sandbox apps, launch isolated browser / Explorer (`/separate`) / PowerShell, and run **1-Click Live Isolation Proof**.
  - **Android**: Single 1.0 MB APK compatible from **Android 5.0 (API 21) through Android 15/16 (API 35)** across all ABIs (tested on Samsung One UI), auto-detects existing Work Profiles for 1-tap direct entry, installs local APKs, freezes background apps to zero wakeups, and nukes the entire sandbox in 3 seconds.

---

## 🏗 System-Level Architecture

<div align="center">
  <img src="docs/images/architecture-diagram.svg" alt="ZeroBox OS-Level Isolation Architecture" width="100%" />
</div>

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

### 💻 Windows (`ZeroBox-Windows-v2.1.exe`)
1. Download **`ZeroBox-Windows-v2.1.exe`** (110 KB standalone, zero runtime dependencies, Windows 10/11).
2. Click **`切到 D:`** (or **Custom Folder**) in the top bar to place sandbox storage on any drive.
3. Click **Install Full Virtualization Kernel (Sandboxie-Plus)** to unlock full `.exe` / `.msi` installation inside your virtual disk, drag-and-drop installers straight onto the window, launch the isolated browser/Explorer/PowerShell, and run **Live Isolation Proof**.

### 📱 Android (`ZeroBox-Android-v2.4.apk`, No Root)
1. Install **`ZeroBox-Android-v2.4.apk`** (universal ABI, **Android 5.0 API 21 – Android 15/16 API 35**, dual v1 + v2 signed).
2. Open ZeroBox and tap **Create No-Root Isolated Space** (`ACTION_PROVISION_MANAGED_PROFILE` with full Android 12–16 `GET_PROVISIONING_MODE` & `ADMIN_POLICY_COMPLIANCE` support).
3. Once created, the main ZeroBox icon automatically switches to a 1-tap **Enter ZeroBox Isolated Sandbox →** button.
4. Install local APKs, freeze/unfreeze apps with zero background wakeups, toggle Air-Gap VPN, verify isolation live, or wipe the entire Work Profile cleanly in 3 seconds.

---

## 🔧 Build From Source

```powershell
# Windows (uses built-in Windows .NET 4.8 csc.exe — zero dependencies)
.\windows\build.ps1
.\dist\ZeroBox_SelfTest.exe --self-test

# Android (portable self-contained JDK 17 + Gradle 8.7 + SDK 35 builder)
.\android\build-apk.ps1
```

---

## 🙏 Open-Source Acknowledgments

- [**sandboxie-plus/Sandboxie**](https://github.com/sandboxie-plus/Sandboxie)
- [**PeterCxy/Shelter**](https://github.com/PeterCxy/Shelter) & **Oasis Feng / Insular**
- [**M66B/NetGuard**](https://github.com/M66B/NetGuard)
- [**googlesamples/android-testdpc**](https://github.com/googlesamples/android-testdpc)

---

## 📄 License

Licensed under the [MIT License](LICENSE).
