# Eyes Mod Suite

**1.0.0-rc.1 · by Kibokit**  
Unofficial mod for **Eyes – The Horror Game 2.2 (Windows, Unity 4.1.2f1, x86)**.

[Русский](README.ru.md) · [Changelog](CHANGELOG.md) · [Technical documentation](DEVELOPMENT.md) · [Testing](TESTING.md)

## Features

- Mod loader with dependency checks, load order, safe mode and logging.
- Native Mods button, mod manager, metadata and configurable settings.
- API for game events, player, monster and world; live configuration and selected method hooks.
- Resource helpers, automatic local assembly patching, backups, uninstall and SDK.

## Requirements

- Your own original Eyes 2.2 Windows installation. The modern Steam/mobile versions are not supported.
- Windows PowerShell 5.1 and .NET Framework 4.x; source builds additionally require a .NET Framework C# compiler. Mono.Cecil 0.11.5 is downloaded from NuGet for the patcher (or supply `-CecilPath`). No Visual Studio or dnSpy is required.
- Install on a clean copy first. If Speedrun Tools is already installed, roll it back or use a clean copy; Suite installation must not replace its extended runtime.

## Installation

1. Close Eyes and back up your game folder.
2. Download the release ZIP, extract it to a separate directory, and run `Install.cmd`.
3. Enter the path to the folder containing `eyes-2.2-windows.exe`, or press Enter to use the default Desktop path. A dry build/patch check runs first. Type `YES` to install after it succeeds.
4. Open Eyes and use Mods in the main menu.

Alternatively, in Windows PowerShell:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\install.ps1 -GamePath 'D:\Games\eyes-2.2-windows' -BuildOnly
powershell -NoProfile -ExecutionPolicy Bypass -File .\install.ps1 -GamePath 'D:\Games\eyes-2.2-windows'
```

A `-source.zip` distribution compiles on your PC. A `-windows.zip` distribution contains prebuilt project DLLs and the patcher; it checks their SHA-256 manifest and patches your own game files locally. It does not need a compiler to install. `-CompileFromSource` forces compilation. No original or patched game DLLs are distributed. The installer uses a process-local PowerShell execution policy override, not a system-wide change. Inspect scripts before running them.

## Recovery

Close Eyes and run `uninstall.ps1` in Windows PowerShell with the same `-GamePath`. See DEVELOPMENT.md for options and backup behavior. Remove or roll back Speedrun Tools before uninstalling Suite. Backups are stored in `ModBackups`; retain them. Suite safe mode: create `Config/SafeMode.flag`, restart, and delete it to restore normal loading. Logs: `Logs/ModLoader.log` and the game's `output_log.txt`.

## Release status and limitations

The 0.9.0 framework passed the reported 14-step Windows test on an existing installation. This candidate packages the same component versions (Loader 0.3.0 / API 0.2.0 / Manager 0.5.0), with new distribution scripts. The new prebuilt installer and release packaging still require Windows testing, including a clean installation. See TESTING.md and RELEASE-CHECKLIST.md.

Hooks are limited to explicitly instrumented targets. DLL mods run with the game’s permissions; only load trusted code.

## Build and publish

See [RELEASING.md](RELEASING.md). The source package is intended for a GitHub pre-release. Once a binary package passes the checklist, upload that ZIP and its checksum as release assets.

## Credits and license

Author: **Kibokit**. Independent fan project, not affiliated with the game developers. Game, Unity and NGUI assets/code belong to their respective owners; the original game is not included. The MIT license applies only to original project code and documentation; it does not grant rights to the game or third-party components. Mono.Cecil is a separate dependency, obtained from its official NuGet package.
