# Contributing to PWM

<p align="center">
  <a href="https://www.dllusion.com"><img src="assets/dllusion-badge.svg" alt="Studio DLLusion www.dllusion.com .keng" height="32" /></a>
</p>

<p align="center">
  <img src="assets/dllusion-divider.svg" alt="Section divider" width="100%" />
</p>

## Contributing to Free Software by Studio DLLusion

Welcome! **PWM** is a solo project by **.keng** under **Studio DLLusion** ([www.dllusion.com](https://www.dllusion.com)), built for everyone, never for corporate profit or paywalls. Community contributions that improve reliability, cryptographic rigor, accessibility, translations, or performance are warmly welcome.

### 1. Core Architectural & Studio Principles

Every contribution must uphold these invariants:

1. **100% Offline Isolation**: Zero cloud services, zero telemetry, zero outbound network requests, and zero browser or socket dependencies.
2. **Honest Security Semantics**: Cryptographic primitives, memory wiping, screen-capture shields, and decoy guards must be backed by deterministic unit tests and clear, truthful user messaging.
3. **Preservation of License & Attribution**: [`LICENSE`](LICENSE) (PolyForm Noncommercial License 1.0.0), [`NOTICE`](NOTICE), and the **DLLusion / .keng** copyright headers (including `https://www.dllusion.com` and `https://www.youtube.com/channel/UC4IqXVd9iyJKWGw0u-aQWBg`) must remain intact across all files. Every newly added source file must include the Studio header at the top.
4. **Noncommercial Commitment**: Contributions are permanently shared for the community under the PolyForm Noncommercial License 1.0.0 (`PolyForm-Noncommercial-1.0.0`).

### 2. Pull Request Workflow

1. **Fork** [`OpenforEveryone-Fu-The-Corpos/PWM`](https://github.com/OpenforEveryone-Fu-The-Corpos/PWM) on GitHub.
2. **Create a branch** for your change (`git switch --create feat/short_description`).
3. **Verify builds and tests locally** before opening a PR:
   ```powershell
   dotnet build Pwm.sln -c Release
   dotnet test tests/Pwm.Core.Tests -c Release
   ```
4. **Open a Pull Request** summarizing what changed and how it was verified.

### 3. Reporting Bugs

* Include clear reproduction steps, your Windows 10/11 build version, and expected versus actual behavior.
* Never attach personal `.pwv` vault files, keyfiles, or real passwords to public GitHub issues.
