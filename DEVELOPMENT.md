# Eyes Mod Suite 0.9.0 — testing release
**Author: Kibokit** · Eyes 2.2 Windows · Unity 4.1.2f1 / Mono x86

This source distribution updates the existing framework: Loader 0.3.0, API 0.2.0, Manager 0.5.0, installer and SDK previews. It does not contain original game DLLs or executable files. All game-runtime libraries are built on your PC against the original managed libraries. No dnSpy editing is required for this installation.

## Install / update

1. Close Eyes (including any background process) and dnSpy if it holds files open. Keep the original ZIP and a copy of the working game folder.
2. Extract this archive into a new directory. Open Windows PowerShell there. Run a dry build first:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\install.ps1 -BuildOnly
```

3. If successful, install:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\install.ps1
```

Use `-GamePath 'D:\Games\eyes-2.2-windows'` if the game is elsewhere. Windows PowerShell 5.1 and the Windows .NET Framework compilers are required. The installer checks the exact SHA-256 of the supplied UnityEngine.dll, then compiles all new components and patches a **copy** of Assembly-UnityScript.dll and Assembly-CSharp-firstpass.dll. It does not replace game files until compilation and patching succeed. `MenuScene.Awake` is intentionally replaced (including your legacy loader); unrelated changes elsewhere are not intentionally overwritten. The current modified DLLs are backed up. Only one supported build has been inspected.

The desktop patch tool uses Mono.Cecil 0.11.5 (`lib/net40/Mono.Cecil.dll`) from https://www.nuget.org/packages/Mono.Cecil/0.11.5. The script downloads this dependency if needed. If access to NuGet fails, extract the package yourself and use `-CecilPath 'C:\path\Mono.Cecil.dll'`. Cecil runs only in the desktop tool, not in Unity 4.1.2. The archive is source-only; no compiled DLLs, external packages or game assets are bundled. On an installation error, the script attempts to restore the immediately previous files. `ModBackups` contains snapshots.

4. Start Eyes. The Mods button and F6 should work like before, with Manager 0.5.0 / Loader 0.3.0 in the header. API diagnostic settings now update as soon as Save is pressed; old mods still need a restart unless they subscribe to the new event. F7 and F8 continue to be available for the diagnostic and original test mod, when enabled.

## Recovery / uninstall

Hold **Shift** during startup to request safe mode. More reliable recovery: close Eyes and create an empty `Config/SafeMode.flag`. Safe mode loads the API and manager but skips other mods. Delete the flag and restart after resolving a problem. It cannot repair a broken core runtime or damaged game DLL. Use `uninstall.ps1` for that.

```powershell
# Return to the state before the suite was first installed (possibly your old loader 0.2.0):
powershell -NoProfile -ExecutionPolicy Bypass -File .\uninstall.ps1
# Restore the snapshot immediately preceding the last update instead:
powershell -NoProfile -ExecutionPolicy Bypass -File .\uninstall.ps1 -Latest
# Return to vanilla using your original archive (hashes are checked):
powershell -NoProfile -ExecutionPolicy Bypass -File .\uninstall.ps1 -OriginalGameZip 'C:\path\eyes-2.2-windows.zip'
```

The vanilla option restores the two original game assemblies and removes the known core framework files; third-party mods, configs, logs and backups are kept, but the game no longer loads them. It will remove other edits to these two assemblies, so it first saves copies. If a rollback fails, close any application holding the DLLs and restore the listed snapshot manually. Do not delete the backups until tested.

## Loader metadata

Create a UTF-8 `YourMod.modinfo` alongside `YourMod.dll`:

```ini
name=Example Mod
version=1.2.0
author=Kibokit
description=Example description.
api=0.2.0
depends=OtherMod.dll>=1.1.0,AnotherMod.dll
libraries=Support.dll
order=100
```

`api` is a minimum API version; `depends` lists required initialized mods with optional minimum versions, compared numerically (one to four nonnegative components, no prerelease suffixes). Dependencies load before dependents, independent of order. The order number sorts independent entries (lower first, then filename). Core bootstrap and manager have priority. Missing, disabled, failed, old-version or cyclic dependencies stop the dependent mod from loading. Older mods without metadata continue to load if enabled. A DLL with no entry point is not a mod: place support DLLs in `Mods/Libraries`, using their assembly simple name as the filename. A resolver handles missing referenced assemblies from that directory; `libraries` checks presence before running the mod. This does not isolate conflicting versions of the same assembly or provide a security sandbox. Only install DLLs you trust. Errors during initialization are isolated where possible, not a guarantee against native crashes or a mod that hangs.

Use `details` in the manager to see status, author, dependency information, versions and library declarations. `Logs/ModLoader.log` records loader, initialization and hook errors (rotates at ~2 MiB on startup). Mods can use `EyesLoader.Log.Info`, `Warn` and `Error`; normal Unity Debug logs still go to `output_log.txt`. There is no global interception of every Unity log.

## SDK and verification

See `SDK/README.md` and `TESTING.md`. The previous API reference is retained for existing game methods. It describes 0.1.0 behavior; where it differs from this document, the new documentation takes precedence.

Status: experimental source release, not a certified stable 1.0. The supplied original assemblies and decompiled classes were examined and hook targets matched; the Windows compiler, Mono.Cecil execution and Unity runtime were not available in the creation environment. Compilation, IL verification and actual in-game behavior must be tested on Windows. Do not treat the supplied example or installer as already tested in-game.
