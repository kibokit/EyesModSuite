# Eyes Mod SDK preview — Kibokit

Reference `EyesModAPI.dll` and `EyesModRuntime.dll` from Managed and the original Unity libraries. The supplied `build-mod.ps1` targets the game's old CLR and C# compiler. Every mod implements `EyesMod.EntryPoint.Initialize()` as a public static parameterless method. All Unity-facing operations and hook registration should run on the main Unity thread.

```powershell
# from the SDK folder (after installing the suite)
powershell -NoProfile -ExecutionPolicy Bypass -File .\build-mod.ps1 -Install
```

Without `-Install`, only a DLL is built. For your own single-source mod: `-Name BetterAI -Source .\BetterAI.cs`. Matching `.modinfo` and `.modsettings` beside the script are copied if present. For larger projects compile multiple source files with equivalent references and flags. The example is not installed by the suite installer; opt in separately. It logs game starts and sack clicks and demonstrates a float argument hook; the default FOV scale is neutral.

## Live config

```csharp
API.OnConfigChanged += delegate(string id) {
    if (id == "BetterAI") {
        ModConfig cfg = new ModConfig(id);
        // Re-read settings and apply them to your running mod.
    }
};
```

The manager raises the event with the `config=` ID after saving. `ModConfig.Save()` also raises it. `Reload()` refreshes an existing ModConfig instance. Do not call Save unconditionally from the event handler (it would recursively raise the event). Changes made by editing files outside the manager are not automatically watched. The previous declarative setting schema (bool, int, float, choice, key, text) remains compatible. Core API and existing game snapshot events remain available. These game events still sample state, rather than automatically using the new hook dispatcher.

## Installed method hooks

The installer instruments the following specific methods. The hook API does **not** dynamically patch arbitrary methods; a new target requires expanding and rerunning the installer. Both prefix and postfix execute on the original call thread. Postfix runs when the method returns normally or when skipped by a prefix, not when the original throws.

| Method ID | Arguments | Return |
|---|---|---|
| `TakeIt.clicked` | none | void |
| `Eye.clicked` | none | void |
| `Environment.changeCameraToGirl` | none | void |
| `Environment.changeCameraToPlayer` | none | void |
| `FootSteps.SetSpeed` | none | void |
| `Girl.cameraFoV` | float | void |
| `AIPath.whichFloor` | UnityEngine.Vector3 | int |

```csharp
using EyesLoader;
using UnityEngine;
// In Initialize():
Hooks.AddPrefix("Girl.cameraFoV", delegate(HookCall call) {
    call.Arguments[0] = (float)call.GetArgument(0) * 0.8f;
});
Hooks.AddPostfix("TakeIt.clicked", delegate(HookCall call) {
    Log.Info("MyMod", "click processed");
});
```

`HookCall.Instance` is the game object/component instance (`this`). `Arguments` is the boxed argument array. Replace a value with the **same type**. `Cancel=true` skips the original; set `Result` to the required return type for nonvoid methods. A postfix can replace `Result`. For example, a test-only prefix on `AIPath.whichFloor` can set `Cancel=true; Result=1;` (do not use that in normal play because it can break navigation). Invalid types fall back to the original argument or valid default/result. Handlers run in registration order. Exceptions are logged per handler, but modifications already made to the call are not rolled back. Store your delegate instance if you need to call `RemovePrefix`/`RemovePostfix`. Avoid repeated logging or allocation on hot methods. This is a limited install-time alternative to Harmony, not a full Harmony-compatible implementation.

## Resources

Keep your files in `Mods/Assets/<modId>/...`, then call:

```csharp
Texture2D icon = ModAssets.LoadTexture("BetterAI", "icon.png");
AssetBundle bundle = ModAssets.LoadBundle("BetterAI", "models.unity3d");
if (bundle != null) {
    GameObject prefab = bundle.Load("MonsterPrefab", typeof(GameObject)) as GameObject;
    if (prefab != null) UnityEngine.Object.Instantiate(prefab);
    bundle.Unload(false);
}
```

For audio on a MonoBehaviour, use `StartCoroutine(ModAssets.LoadAudio("BetterAI", "sound.wav", false, OnAudioLoaded));`, where `OnAudioLoaded(AudioClip clip, string error)` is a callback. Runtime support for audio formats depends on the Unity player; test WAV/OGG. `LoadBundleAsync` returns an `AssetBundleCreateRequest`, so yield it then inspect `assetBundle`. `ReadBytes` and `GetPath` are also available. Destroy unused textures, clips and instantiated objects as appropriate. Unity 4.1.2 Windows bundles must be built for a compatible old Unity version/platform; modern Unity bundles, arbitrary FBX/OBJ models and shader formats are not automatically converted by the API. No sample third-party assets are bundled.

## Existing game API

See `API-0.1-reference.md` for Player, Monster, Game, World, GameSnapshot and their events. The new API preserves their signatures and the original assembly version for backward compatibility. The metadata version is now 0.2.0.
