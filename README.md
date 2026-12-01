# PWM – Offline Password Manager

A 100 % offline password manager for Windows 10/11, built with C# / .NET 8 / WPF.
No network code, no telemetry, no cloud. All data stays in a local folder.

## Build & run

```powershell
dotnet build Pwm.sln -c Release
dotnet run --project src/Pwm.App
dotnet test tests/Pwm.Core.Tests
```

Optional: `Pwm.App.exe --data <folder>` uses another data folder (default: `%LOCALAPPDATA%\PWM`).

## Projects

| Project | Purpose |
|---|---|
| `src/Pwm.Core` | Crypto, vault file format, vault manager, backups, brute-force guard, generator, strength meter, decoys. No UI, fully unit-tested. |
| `src/Pwm.App` | WPF UI (dark theme): lock screen, vault/category tree, spreadsheet-style grid, dialogs. |
| `tests/Pwm.Core.Tests` | xUnit tests for the core. |

## Security design

* **Key derivation:** Argon2id (64 MiB, 3 iterations, parallelism 4) turns the password into a key-encryption key.
* **Encryption:** each vault has a random 256-bit data key. Vault content is encrypted with **AES-256-GCM**; the data key is wrapped with the key-encryption key (also AES-256-GCM).
* **File format (`.pwv`):** `"PWMV" | version | header JSON | nonce | tag | ciphertext`. The header (vault id, KDF parameters, salt, wrapped key) is authenticated as GCM associated data, so any tampering, including weakening the KDF parameters, is detected. Writes are atomic (temp file + replace).
* **Vault modes:** one master password for all vaults, or one password per vault (switchable in Settings).
* **Brute-force delay:** after 3 failed attempts an exponential delay applies (2 s, 4 s, … up to 5 min), persisted across restarts.
* **Auto-lock:** after inactivity (default 5 min), on minimize, on Windows lock and on sleep. Keys are zeroed on lock.
* **Clipboard:** copied secrets are excluded from Windows clipboard history/cloud clipboard and cleared after 20 s (configurable).
* **Backups:** encrypted, versioned copies of the vault file (automatic on save, at most every 10 minutes, plus manual), retention configurable. Restoring backs up the current state first.
* **Expiry:** every entry expires by default (90 days, toggleable per entry); a recommended interval is derived from password strength. Filters show expired/expiring and weak passwords.
* **Decoy entries (honeypots):** realistic fake entries that blend in with real data. The decoy flag lives only inside the encrypted payload. Revealing, copying, editing or deleting a decoy immediately locks all vaults, writes a `HoneypotTriggered` audit event and shows an alert on the lock screen. The list of decoys is only shown after re-entering the password.
* **Audit log:** security events are stored encrypted inside each vault.

## Appearance (fully customizable)

Sidebar → **Appearance** (or Settings → Appearance…), all changes preview live:

* **Templates:** 11 built-in themes (Emerald Dark, Midnight Blue, Graphite Amber, Violet Night, Arctic, Crimson, Terminal, High Contrast, Paper Light, Office Light, Sand Light). Save your own as templates, export them as `.json` and import them on another PC.
* **Colors:** all 14 colour tokens editable (colour picker with hue/saturation/brightness, palette, or hex). Hover/selection/tint shades are derived automatically.
* **Typography:** any installed interface font, font size, monospace font for passwords.
* **Layout:** corner radius (0 = angular), interface scale 70–200 %, sidebar width, accent stripe, status bar, tree counts.
* **Grid:** row height, grid lines (all/horizontal/vertical/none), alternating rows, bold titles, date format (presets or any .NET format), password mask characters, visible columns.

Stored in `appearance.json`; custom templates in `themes\`.

## Data folder

```
%LOCALAPPDATA%\PWM\
  workspace.json   non-secret settings and the vault list
  security.json    failed-attempt counters (no secrets)
  vaults\*.pwv     encrypted vaults
  backups\<id>\    encrypted backup versions
```
