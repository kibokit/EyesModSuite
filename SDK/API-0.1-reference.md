> Historical API 0.1.0 reference retained for method signatures. Use the suite README for installation and live-config behavior.

# Eyes Mod API 0.1.0 (Eyes 2.2 / Unity 4.1.2f1)

Requires the existing EyesModLoader 0.1.0 patch in MenuScene.Awake. This package never changes original game DLLs. Close the game, extract the ZIP, run in PowerShell:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1
```

If the game is not on Desktop, add `-GamePath 'D:\Games\eyes-2.2-windows'`.
The script compiles against game libraries, installs API into `eyes-2.2-windows_Data\Managed`, and bootstrap into `Mods`. Keep your existing test mod if desired (F8); this diagnostics uses F7. `Config/EyesModAPI-Diagnostics.cfg`: `Enabled=False` disables diagnostics, not the API; `Overlay=False` starts it hidden. Restart for config changes.

## Developer reference

Namespace: `EyesModAPI`. Reference `EyesModAPI.dll`, UnityEngine and any original libraries needed by your mod. Target old CLR using the included build script as a model. Main thread only. Call `API.Initialize()` (idempotent) before subscribing if necessary. Keep `EyesMod.EntryPoint.Initialize()` public static, parameterless in each mod. Example:

```csharp
using EyesModAPI;
using UnityEngine;
namespace EyesMod {
    public static class EntryPoint {
        public static void Initialize() {
            API.Initialize();
            API.OnSackCollected += OnSack;
        }
        private static void OnSack(int amount, GameSnapshot state) {
            Debug.Log("Collected: " + amount + "; total: " + state.Sacks);
        }
    }
}
```

Events:
- `OnGameStarted`, `OnPlayerDeath`, `OnGameWon`, `OnHuntStarted`, `OnHuntEnded`: `(GameSnapshot state)`.
- `OnSackCollected`, `OnEyeCollected`, `OnEyeUsed`: `(int amount, GameSnapshot state)`; amount can exceed one if changes are batched.
- `OnGameEnded`: `(GameEndReason reason, GameSnapshot state)`; Death, Victory, LeftScene. Fires once per observed run.
- `OnSceneChanged`: `(string previous, string current)`; previous is null for initial scene, same scene name is possible on reload.
- `OnDifficultyChanged`: `(int previous, int current)`; 0/1/2 = Noob/Player/Gosu. Null/unknown game difficulty treated as normal (1), same as original difficulty fallback.

`Game.Snapshot` contains observed state; null outside Game scene; frozen at end until scene changes. `Game.IsRunning` vs `Game.IsInGame` distinguish active run and scene presence. `Game.SetDifficulty(int)` only outside Game scene; UI may overwrite it. `GameSnapshot.ElapsedSeconds` sums scaled deltaTime while unpaused. It is not a speedrun timer.

`Player.Object`, `Player.Motor`, `Player.Footsteps`, `Player.Stamina`, `TrySetStamina`, `TryGetPosition`, `TryGetVelocity`, `TryGetMovementLimit`. `Monster.Object`, `Monster.Behaviour`, `Monster.Controller`, `Monster.IsHunting`, `TryGetPosition`, `TryGetTarget`, `TryGetSpeed`, `TrySetSpeed`. Original game may overwrite modified stamina/speed. `World.GetRemainingSacks`, `GetRemainingEyes`, `GetActiveKeys`, `GetActiveDoors` return active objects; call on demand, not every frame. Door list includes only Door components, not every possible special door type. Treat Unity objects as scene-bound; do not retain across scene loads.

`new ModConfig("YourMod")`, `GetString/GetBool/GetInt/GetFloat(key, default)`, `SetString/SetBool/SetInt/SetFloat(key,value)`, `Save()`. Config is plain key=value text, one line per entry. Mod IDs use ASCII letters/digits/underscore/hyphen. Save rewrites sorted keys (comments are not preserved).

## Limitations
This is a polling API, not a method patcher. State sampled in LateUpdate; changes within one frame can be combined or missed; changes made by other mods may look like game events. Eye use inferred from inventory and collected-eye counter. Initial state is a baseline. No object identity in item events. Hunt uses enabled AIPath and isHunting. Death/victory use Environment flags, exit fallback uses the last available snapshot (flags may be stale in that snapshot). Scene-specific objects are unavailable outside Game. Exceptions from subscribers are logged individually. Diagnostics reads only; it does not change game difficulty, player or monster.

Built for the original Windows game libraries supplied by the user. Source/API signatures checked against exported code; compilation and runtime not yet verified here. To uninstall, close game, remove `Mods/EyesModAPIBootstrap.dll` and `Managed/EyesModAPI.dll` (first remove mods depending on it), optionally remove config file. Existing loader and game DLLs are untouched. Only install DLLs from trusted sources: mods execute with your account's permissions.
