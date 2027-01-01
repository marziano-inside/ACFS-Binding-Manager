# ACFS Binding Manager

![Alto Comando Flotta Stellare](assets/logo.png)

**An independent Windows bindings editor for Elite Dangerous.**

[Italiano](docs/README.it.md) · [Deutsch](docs/README.de.md) · [Quick guide (IT/EN/DE)](docs/ACFS-Binding-Manager-0.7.2-Manual-IT-EN-DE.pdf)

ACFS Binding Manager edits game binding profiles directly, helping pilots manage input assignments beyond the limitations of the in-game editor.

![Binding editor](docs/screenshots/it-overview.png)

## Features

- Detect DirectInput devices and monitor buttons, hats and axes.
- Assign controls in one click; manage primary, secondary and axis slots.
- Swap primary and secondary bindings in one click, including modifiers. [What’s new in v0.7.3](docs/releases/v0.7.3.md).
- Preview analog deadzones and report possible overlaps without blocking assignments.
- Find every use of a physical input and navigate to the exact command and slot.
- Create named presets, migrate devices, merge empty bindings, and save backups.
- Detect Steam, Epic Games and Frontier installations; distinguish Live and Legacy.
- Activate a named preset on save or manually; verify the selection file.
- Italian (default), English and German interface, with command names in English.
- Orange theme and optional green Marziano Mode.

## Installation and use

Download the Windows x64 package from **Releases**, extract it and start `ACFSBindingManager.exe`. No installer or administrator privileges needed. Requires Windows and .NET Framework 4.x. The executable is unsigned.

Close Elite Dangerous before changing or activating a profile. Create a named copy first; choose **Save preset** after edits. Enable automatic activation in Options or use **Activate preset**. Check **Next launch** in the header. The app verifies the selection file, not whether the game will accept every binding.

## Build and tests

From PowerShell on Windows:

```powershell
.\Build.ps1
.\Build.ps1 -Test
.\Build.ps1 -GuiTests
```

The executable is written to `build/` and embeds the ACFS logo, application icon and Marziano Mode icon by default. No external graphics are required at runtime. Portable automated tests use synthetic fixtures and do not require the game or hardware. GUI tests require an interactive Windows desktop. Do not use personal binding files as test fixtures.

## Status

Current version: **0.7.3**. See [CHANGELOG](CHANGELOG.md). Report bugs and ideas using Issues. The software (code, build scripts, tests and executable) is licensed under [GPL-3.0-only](LICENSE). Original manual text is CC BY-SA 4.0. ACFS branding and third-party material are excluded; see [NOTICE](NOTICE.md). Run ` .\Build.ps1 -NoBranding -Test` to compile and test a neutral edition yourself.

Independent community project, not affiliated with Frontier Developments. Elite Dangerous is the property of its respective rights holders.

## About Alto Comando Flotta Stellare

ACFS is an Italian Elite Dangerous squadron focused on playing together, helping new pilots and supporting its in-game faction, Flotta Stellare.

[Website](https://flottastellare.it/) · [Discord](https://discord.gg/TQcbuT7z8D) · [Facebook](https://facebook.com/Altocomandoflottastellare) · [YouTube](https://www.youtube.com/@altocomandoflottastellare) · [Instagram](https://instagram.com/flottastellare) · [Telegram](https://t.me/flottastellare)
