# Publishing Eyes Mod Suite

Author: Kibokit. First confirm that you agree to the MIT license for the original project code; review third-party notices and do not upload any game files.

## Build the Windows ZIP

Use a separate, clean test installation of Eyes 2.2; close the game. A clean game copy is recommended, not an already patched working installation. Extract the source archive, then in Windows PowerShell run:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\build-release.ps1 -GamePath 'D:\Games\eyes-2.2-windows'
```

Optional: `-CecilPath 'C:\tools\Mono.Cecil.dll'`. The builder runs the existing compilation and dry patch workflow and uses an explicit allowlist to package project source, scripts, docs and only project-built binaries. It excludes the `patched` output directory, game DLLs, Mono.Cecil, backups and private configs. The game is not changed. The `dist` directory receives a `-windows.zip` and matching `.sha256` file. An existing ZIP is not overwritten.

Test the Windows ZIP separately from source, including `Install.cmd`, `-BuildOnly`, and the game tests in TESTING.md. Check RELEASE-CHECKLIST.md. The new distribution scripts have not yet been executed on Windows. Do not mark the release stable before the checklist passes.

## GitHub

1. Create a public repository named `EyesModSuite`. Upload the contents of the source archive, including the license and README, not the game or any build output. The `.gitignore` is provided to avoid committing local build files.
2. Create a release tag `v1.0.0-rc.1` and select **Set as a pre-release**. Copy the text from RELEASE-NOTES.md.
3. Upload the verified `-windows.zip` and `.sha256` file as release assets. Optionally upload the source ZIP too. Do not upload the build staging folder.
4. Add actual in-game screenshots only after checking that they show the current version and do not include private paths or error logs.

Link to the Suite release from Speedrun Tools.
