# PWM Patch Notes

## Release 1.0.0

First official Studio DLLusion release of **PWM** — a 100% offline password vault for Windows with real security hardening, a proper icon and logo, 46 languages, and zero cloud dependencies.

* **Stronger vault crypto & real key rotation**: Upgraded default Argon2id parameters to `256 MiB` RAM / `4` iterations. Changing your password now generates a brand-new 256-bit `DataKey` and re-keys all existing local `.pwv` backups so an old leaked password can no longer open past snapshots or compromise future saves.
* **RAM hygiene & OS screen protection**: Passwords, notes, and history stay encrypted in RAM via ephemeral AES-256-GCM buffers (`SecretBuffer`) and get wiped on lock. Every window is shielded from screenshots and screen capture by default (`SetWindowDisplayAffinity`), plus an automatic Privacy Veil hides your vault whenever the window loses focus.
* **Second-factor keyfiles, DPAPI & tamper-proof lockout**: Add an optional 64-byte random keyfile or bind vaults to your Windows user account via DPAPI. The brute-force delay state (`security.json`) is sealed with DPAPI and mirrored in `HKCU`, so simply deleting the file can't reset failed attempts or hide a decoy alert.
* **Smarter decoy honeypots**: Replaced the small static decoy list with a randomized generator plus custom decoy entries. Drag-and-drop moves now trigger honeypot lockdown too, and vault names are no longer stored in cleartext inside `workspace.json`.
* **46 offline languages**: Switch live between 46 built-in languages (including RTL and custom JSON pack import/export) right from Setup, the Lock Screen, or Settings.
* **New logo, standalone `PWM.exe` & Studio attribution**: Replaced the placeholder square with a proper vector shield logo and multi-size `.ico`, added the Studio DLLusion / `.keng` credits & PolyForm Noncommercial 1.0.0 license agreement, and packaged everything into a single self-contained `PWM.exe`.
