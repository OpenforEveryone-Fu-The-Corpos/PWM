<div align="center">

<a href="https://www.dllusion.com">
  <img src="assets/dllusion-hero.svg" alt="PWM · Offline Password Vault · Studio DLLusion · www.dllusion.com" width="100%" />
</a>

<br />
<br />

<a href="https://www.dllusion.com"><img src="assets/nav-website.svg" alt="DLLusion Official Website www.dllusion.com" height="34" /></a>&nbsp;
<a href="https://www.youtube.com/channel/UC4IqXVd9iyJKWGw0u-aQWBg"><img src="assets/nav-youtube.svg" alt="YouTube .keng" height="34" /></a>&nbsp;
<a href="#download"><img src="assets/nav-download.svg" alt="Download Portable EXE" height="34" /></a>&nbsp;
<a href="#architecture"><img src="assets/nav-architecture.svg" alt="Architecture" height="34" /></a>&nbsp;
<a href="#security"><img src="assets/nav-security.svg" alt="Security Model" height="34" /></a>&nbsp;
<a href="#clone"><img src="assets/nav-build.svg" alt="Build from Source" height="34" /></a>&nbsp;
<a href="LICENSE"><img src="assets/nav-license.svg" alt="Noncommercial 1.0.0" height="34" /></a>

<br />
<br />

<a href="https://www.dllusion.com">
  <img src="assets/dllusion-badge.svg" alt="Studio DLLusion · www.dllusion.com · .keng" height="32" />
</a>

</div>

<br />

<img src="assets/dllusion-divider.svg" alt="" width="100%" />

<a id="about"></a>

# PWM · Offline Password Vault

Developed by **[Studio DLLusion](https://www.dllusion.com)** (`www.dllusion.com`, founded by **.keng**) · free for all people, never for corporate profit or the top 1%.

> **Your keys belong on your machine. Never theirs.**

**PWM** is an open, source-available, **100% offline password vault** for Windows 10/11 created solo by **.keng** at **Studio DLLusion** ([www.dllusion.com](https://www.dllusion.com)). The mission is to build uncompromising local desktop software with zero paywalls, zero cloud sync, zero telemetry, and zero corporate control. Everyone is welcome to use the software for personal and noncommercial purposes, inspect every cryptographic line, and contribute to the project. Commercial resale or corporate exploitation is strictly prohibited.

<br />

<img src="assets/dllusion-bento.svg" alt="PWM Six Core Vault Pillars Bento Grid" width="100%" />

<br />

<img src="assets/dllusion-divider.svg" alt="" width="100%" />

<a id="download"></a>

## Download & Install (Windows)

Download and run the Windows setup installer directly from this repository — **no `.NET` installation and no administrator rights required**:

* **[Download PWM-Setup.exe (v1.0.0)](https://github.com/OpenforEveryone-Fu-The-Corpos/PWM/raw/main/PWM-Setup.exe)** (`62.46 MB` · [`PWM-Setup.exe`](PWM-Setup.exe))
* **Platform**: Windows 10 (20H1+) / Windows 11 (64-bit), completely self-contained.
* **No Admin Privileges Required**: Installs per-user into `%LOCALAPPDATA%\Programs\PWM` with Start Menu and optional Desktop shortcuts plus a clean Windows Uninstaller. Encrypted local vaults in `%LOCALAPPDATA%\PWM` are never deleted on upgrade or uninstall.
* **Portable Custom Folder**: Launch `PWM.exe --data <folder>` to store vaults on an encrypted USB drive or custom path.
* **Windows SmartScreen Note**: Because this is a free, unsigned community release, Windows Defender SmartScreen may display a prompt on first launch — click **More info** → **Run anyway**, verify the SHA-256 hash below, or [build directly from source](#clone).
* **SHA-256 (`PWM-Setup.exe`)**: `85C3FBAC192D5511C373449FA55FB2914F7A1B3C0E3283F5CBBEBC73E8FFE484`

<img src="assets/dllusion-divider.svg" alt="" width="100%" />

<a id="screenshots"></a>

## Screenshots (Synthetic Demo Vault)

<p align="center">
  <img src="assets/screenshots/vault-overview.png" alt="PWM Main Vault Overview with Categories, Masked Secrets, and Expiry Status Pills" width="100%" />
</p>

<table>
  <tr>
    <td align="center" width="50%">
      <img src="assets/screenshots/entry-generator.png" alt="Entry Editor and CSPRNG Password / Passphrase Generator" width="100%" />
      <br />
      <sub><strong>Entry Editor &amp; CSPRNG Generator</strong> · Live entropy strength meter, password history &amp; rotation intervals</sub>
    </td>
    <td align="center" width="50%">
      <img src="assets/screenshots/appearance-themes.png" alt="Appearance Studio with 11 Built-in Themes and Full Colour Editor" width="100%" />
      <br />
      <sub><strong>Appearance Studio</strong> · 11 built-in dark &amp; light templates, custom hex tokens, fonts, UI scaling &amp; grid density</sub>
    </td>
  </tr>
  <tr>
    <td align="center" width="50%">
      <img src="assets/screenshots/settings-credits.png" alt="Security Settings, Win32 Screen Shield, Privacy Veil, and Studio DLLusion Attribution" width="100%" />
      <br />
      <sub><strong>Security Shield &amp; 46 Languages</strong> · Win32 capture block, Privacy Veil, DPAPI sealing &amp; Studio DLLusion credits</sub>
    </td>
    <td align="center" width="50%">
      <img src="assets/screenshots/unlock-screen.png" alt="Locked Vault Screen with Honeypot Intrusion Alert and Second-Factor Keyfile" width="100%" />
      <br />
      <sub><strong>Sealed Lock Screen</strong> · Decoy honeypot intrusion alert, optional 2nd-factor keyfile &amp; anti-keylogger scramble keypad</sub>
    </td>
  </tr>
</table>

<img src="assets/dllusion-divider.svg" alt="" width="100%" />

<a id="features"></a>

## Core Capabilities

* **Multi-Vault & Hierarchical Categories**: Organize credentials across multiple encrypted `.pwv` vaults and nested categories with drag-and-drop sorting, instant global search (`Ctrl+F`), and inline spreadsheet editing.
* **Single Master Password or Per-Vault Passwords**: Unlock every vault at once with a single master password, or isolate sensitive vaults with independent passwords and optional 64-byte CSPRNG **second-factor keyfiles**.
* **True `DataKey` Rotation & Re-Keyed Backups**: Changing a vault password generates a brand-new 256-bit `DataKey` and atomically re-encrypts historical `.pwv` backups onto independent fresh keys so a leaked old password never compromises backups or future vault states.
* **Decoy Honeypot Entries (Intrusion Tripwires)**: Realistic or custom decoy entries blend seamlessly into your categories (the decoy flag exists only inside the AES-256-GCM ciphertext). Revealing, copying, moving, editing, or deleting a decoy immediately locks all vaults and writes a `HoneypotTriggered` event to the encrypted audit log.
* **Ephemeral In-Memory Secret Encryption**: Passwords, notes, and password history stay encrypted in RAM via per-entry ephemeral AES-256-GCM buffers (`SecretBuffer`) and are cryptographically zeroed on lock; clipboard verification uses a keyed `HMAC-SHA256` tag rather than keeping plaintext strings in memory.
* **Win32 Screen Shield & Privacy Veil**: Protects windows from screenshots, screen recorders, and Windows Recall via `SetWindowDisplayAffinity(WDA_EXCLUDEFROMCAPTURE)` by default, and automatically masks vault contents when the window loses focus.
* **46 Languages & Live Appearance Studio**: Switch live between 46 built-in languages (including RTL support and custom JSON language pack export/import) and customize all 14 colour tokens, fonts, UI scale (`70–200%`), corner geometry, and visible columns.

<img src="assets/dllusion-divider.svg" alt="" width="100%" />

<a id="architecture"></a>

## Architecture Blueprint

<img src="assets/dllusion-architecture.svg" alt="PWM Five Stage Strict Offline Architecture Blueprint" width="100%" />

<br />

<a id="security"></a>

### Security Model & Honest Boundaries

* **Strict Offline Air Gap**: Zero `HttpClient`, zero sockets, zero telemetry, and zero browser extensions — verified automatically by static source-tree unit tests on every build.
* **Vault File Envelope (`.pwv`)**: `"PWMV" | version | header JSON | 96-bit nonce | 128-bit tag | ciphertext`. Keys are derived via **Argon2id** (`256 MiB` RAM, `4` iterations, parallelism `4`, `32-byte` CSPRNG salt, optionally HMAC-bound with a second-factor keyfile). The entire header — including KDF cost, keyfile flag, and DPAPI flag — is authenticated as GCM Associated Data (`AAD`).
* **NTFS & DPAPI OS Boundaries**: `%LOCALAPPDATA%\PWM` is restricted to the current Windows user `SID` and `SYSTEM`. Vault labels in `workspace.json` and the persistent brute-force lockout state (`security.json` + `HKCU` mirror) are sealed with Windows DPAPI so deleting `security.json` cannot reset failed unlock delays or silence honeypot alerts.
* **Clipboard Hygiene**: Copied credentials opt out of Windows 10/11 Clipboard History and Cloud Clipboard sync and self-clear after 20 seconds (configurable) and immediately on lock.
* **Transparent Local Threat Boundary**: Like any pure software password manager without external hardware confirmation, processes already running with your Windows user privileges (such as active kernel/user-mode malware) can inspect process input while unlocked. Use strong passphrases, optional second-factor keyfiles, and OS disk encryption (BitLocker).

<img src="assets/dllusion-divider.svg" alt="" width="100%" />

<a id="clone"></a>

## Clone & Build from Source

### Requirements

* **Windows 10 / 11 (x64)**
* **.NET 8.0 SDK** (`8.0.100` or newer with Windows Desktop workload)

### Commands

```powershell
git clone https://github.com/OpenforEveryone-Fu-The-Corpos/PWM.git
cd PWM

# 1. Build the entire solution in Release mode
dotnet build Pwm.sln -c Release

# 2. Run the full xUnit security, crypto, localization & air-gap test suite
dotnet test tests/Pwm.Core.Tests -c Release

# 3. Launch in development mode, build portable PWM.exe, or build Windows installer PWM-Setup.exe
dotnet run --project src/Pwm.App
powershell -ExecutionPolicy Bypass -File scripts/build-exe.ps1
powershell -ExecutionPolicy Bypass -File scripts/build-installer.ps1
```

<img src="assets/dllusion-divider.svg" alt="" width="100%" />

## Project Layout

<table>
  <thead>
    <tr>
      <th align="left">Path</th>
      <th align="left">Responsibility</th>
    </tr>
  </thead>
  <tbody>
    <tr>
      <td><code>src/Pwm.Core</code></td>
      <td>Argon2id + keyfile KDF, AES-256-GCM <code>.pwv</code> format with <code>DataKey</code> rotation, <code>SecretBuffer</code> RAM encryption, DPAPI &amp; NTFS ACLs, re-keyed backups, CSPRNG generator, and decoy honeypot engine</td>
    </tr>
    <tr>
      <td><code>src/Pwm.App</code></td>
      <td>Native WPF desktop shell, Win32 <code>SetWindowDisplayAffinity</code> screen shield, Privacy Veil, 46-language live localization engine, Appearance Studio, and Studio DLLusion attribution</td>
    </tr>
    <tr>
      <td><code>tests/Pwm.Core.Tests</code></td>
      <td>xUnit verification suite covering AEAD tamper detection, key rotation, backup re-encryption, brute-force deletion resilience, decoy lockdown, 46-language packs, and air-gap enforcement</td>
    </tr>
    <tr>
      <td><code>scripts/</code></td>
      <td>Deterministic multi-size <code>.ico</code> generator and path-scrubbed single-file <code>PWM.exe</code> release pipeline</td>
    </tr>
    <tr>
      <td><code>assets/</code></td>
      <td>Studio DLLusion Obsidian, Emerald &amp; Crimson vector banners and HiDPI demo vault screenshots</td>
    </tr>
  </tbody>
</table>

<img src="assets/dllusion-divider.svg" alt="" width="100%" />

## Studio & Attribution

<table>
  <thead>
    <tr>
      <th align="left">Role</th>
      <th align="left">Identity</th>
      <th align="left">Official Link</th>
    </tr>
  </thead>
  <tbody>
    <tr>
      <td><strong>Studio</strong></td>
      <td><strong>DLLusion</strong></td>
      <td><a href="https://www.dllusion.com">www.dllusion.com</a></td>
    </tr>
    <tr>
      <td><strong>Founder &amp; Lead Developer</strong></td>
      <td><strong>.keng</strong></td>
      <td><a href="https://www.youtube.com/channel/UC4IqXVd9iyJKWGw0u-aQWBg">Official YouTube Channel (.keng / DLLusion)</a></td>
    </tr>
    <tr>
      <td><strong>Official Repository</strong></td>
      <td><strong>OpenforEveryone-Fu-The-Corpos</strong></td>
      <td><a href="https://github.com/OpenforEveryone-Fu-The-Corpos/PWM">PWM on GitHub</a></td>
    </tr>
    <tr>
      <td><strong>Community</strong></td>
      <td>All Contributors</td>
      <td><a href="https://github.com/OpenforEveryone-Fu-The-Corpos/PWM/graphs/contributors">GitHub Contributors</a></td>
    </tr>
  </tbody>
</table>

> **Required Notice:**
> `Required Notice: Copyright (c) 2026 DLLusion (https://www.dllusion.com) / .keng (https://www.youtube.com/channel/UC4IqXVd9iyJKWGw0u-aQWBg)`
> In any redistribution, fork, modification, or derivative work, the studio name **DLLusion**, the official website [www.dllusion.com](https://www.dllusion.com), the founder and author name **.keng**, and the link to the [official YouTube channel](https://www.youtube.com/channel/UC4IqXVd9iyJKWGw0u-aQWBg) must remain intact in accordance with [LICENSE](LICENSE) and [NOTICE](NOTICE).

<img src="assets/dllusion-divider.svg" alt="" width="100%" />

## Contributing, Disclaimer & License

* **Patch Notes**: See [PATCHNOTES.md](PATCHNOTES.md) for what changed in each release.
* **Contributing**: See [CONTRIBUTING.md](CONTRIBUTING.md) for guidelines on reporting issues and submitting pull requests.
* **Disclaimer**: There is no cloud password recovery. Always store your master password, optional keyfile, and encrypted `.pwv` backups safely.
* **License**: Licensed under the **PolyForm Noncommercial License 1.0.0**. See [LICENSE](LICENSE) and [NOTICE](NOTICE) for full legal terms.

<br />

<div align="center">
  <a href="https://www.dllusion.com">
    <img src="assets/dllusion-footer.svg" alt="The DLLusion Pledge · www.dllusion.com" width="100%" />
  </a>
</div>
