# Windows verification checklist — Kibokit

Use a separate copy of the original game if possible, with `-GamePath`. Close the game between installation operations. Each check must be run before calling this suite stable.

- [ ] `install.ps1 -BuildOnly` completes. Confirm that game DLLs have not changed.
- [ ] `install.ps1` completes, backup exists, and the menu starts without Mono exceptions.
- [ ] Mods button and F6 open Manager 0.5.0 / Loader 0.3.0. Old F8 test mod loads.
- [ ] API 0.2.0 shows game snapshots; collect a sack/eye, use an eye, trigger hunt, die, start again, and test victory.
- [ ] Save diagnostics Overlay=false/true and Enabled=false/true; changes apply immediately without restart, and F7 behaves accordingly.
- [ ] Disable/re-enable EyesTestMod and restart; check statuses and that config persists.
- [ ] Create `Config/SafeMode.flag`, restart, check only the two core entries load. Remove the flag, restart. Also test Shift independently.
- [ ] Install SDK example, inspect `Logs/ModLoader.log`, start a game and collect a sack. Check `TakeIt.clicked` postfix and live settings (Verbose toggle).
- [ ] Test argument hook using SDK example FovScale (then reset to 1).
- [ ] In a separate test mod, verify AIPath.whichFloor postfix can observe the int result, can replace it in a controlled test, and prefix cancellation returns the specified int. Remove the test afterward.
- [ ] Try an example .modinfo with a missing dependency, an impossible API version, and a missing library, one at a time; verify initialization is skipped and manager details explain why. Restore metadata each time.
- [ ] Test two simple SDK mods with a dependency and inverted order; dependency must initialize first. Then create a cycle; both must be skipped.
- [ ] Test valid PNG, local WAV/OGG and a compatible Unity 4.1.2 AssetBundle using SDK helpers. Check error behavior for invalid paths and incompatible bundles.
- [ ] Run uninstall.ps1 on a test copy; verify previous files are restored. Test `-OriginalGameZip` for vanilla restoration.

If the first step fails, send the complete PowerShell output. If Unity fails, send `output_log.txt` and `Logs/ModLoader.log` if generated. Use the backup or uninstall script before continuing experiments.
