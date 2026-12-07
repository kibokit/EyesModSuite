using System;
using System.IO;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using IOPath = System.IO.Path;
using UObj = UnityEngine.Object;
using GameEnvironment = global::Environment;

[assembly: System.Reflection.AssemblyCompany("Kibokit")]
[assembly: System.Reflection.AssemblyTitle("Eyes Mod API")]
[assembly: System.Reflection.AssemblyFileVersion("0.2.0.0")]
namespace EyesModAPI
{
    public delegate void GameHandler(GameSnapshot state);
    public delegate void CountHandler(int amount, GameSnapshot state);
    public delegate void EndHandler(GameEndReason reason, GameSnapshot state);
    public delegate void SceneHandler(string previous, string current);
    public delegate void DifficultyHandler(int previous, int current);
    public enum GameEndReason { Death, Victory, LeftScene }

    public sealed class GameSnapshot
    {
        public readonly int Sacks, RequiredSacks, EyesCollected, EyesAvailable, Stamina, Difficulty;
        public readonly bool IsDead, IsWin, IsHunting, IsPaused, IsViewingMonster;
        public readonly float ElapsedSeconds;
        internal GameSnapshot(GameEnvironment env, float elapsed)
        {
            Sacks = GameEnvironment.playerPoints; RequiredSacks = GameEnvironment.totalPoints;
            EyesCollected = GameEnvironment.playerEyes; EyesAvailable = GameEnvironment.paper;
            Stamina = FootSteps.energy; Difficulty = Game.Difficulty;
            IsDead = GameEnvironment.isDead; IsWin = GameEnvironment.isWin;
            AIPath ai = Monster.Controller;
            IsHunting = ai != null && ai.enabled && ai.isHunting && !IsDead && !IsWin;
            IsPaused = PauseMenu.isPaused || Time.timeScale == 0f;
            IsViewingMonster = env.cameraGirl != null && env.cameraGirl.activeSelf;
            ElapsedSeconds = elapsed;
        }
    }

    public static class API
    {
        public const string Version = "0.2.0";
        private static ApiHost host;
        public static bool IsInitialized { get { return host != null; } }
        public static event GameHandler OnGameStarted, OnPlayerDeath, OnGameWon, OnHuntStarted, OnHuntEnded;
        public static event CountHandler OnSackCollected, OnEyeCollected, OnEyeUsed;
        public static event EndHandler OnGameEnded;
        public static event SceneHandler OnSceneChanged;
        public static event DifficultyHandler OnDifficultyChanged;
        public delegate void ConfigHandler(string modId);
        public static event ConfigHandler OnConfigChanged;
        public static void NotifyConfigChanged(string modId)
        {
            Dispatch<ConfigHandler>(OnConfigChanged, delegate(ConfigHandler h) { h(modId); });
        }
        public static void Initialize()
        {
            if (host != null) return;
            GameObject root = new GameObject("EyesModAPI");
            UObj.DontDestroyOnLoad(root);
            host = (ApiHost)root.AddComponent(typeof(ApiHost));
            if (host == null) { UObj.Destroy(root); throw new InvalidOperationException("Could not attach API host"); }
            Debug.Log("[EyesModAPI] Initialized v" + Version);
        }
        internal static void Error(Exception ex) { EyesLoader.Log.Error("EyesModAPI", ex.ToString()); }
        private static void Dispatch<T>(T handlers, Callback<T> invoke) where T : class
        {
            Delegate d = (object)handlers as Delegate;
            if (d == null) return;
            foreach (Delegate item in d.GetInvocationList())
                try { invoke((T)(object)item); } catch (Exception ex) { Error(ex); }
        }
        private delegate void Callback<T>(T handler);
        private static void Raise(GameHandler handlers, GameSnapshot s)
        { Dispatch<GameHandler>(handlers, delegate(GameHandler h) { h(s); }); }
        private static void RaiseCount(CountHandler handlers, int amount, GameSnapshot s)
        { if (amount > 0) Dispatch<CountHandler>(handlers, delegate(CountHandler h) { h(amount, s); }); }
        internal static void Started(GameSnapshot s) { Raise(OnGameStarted, s); }
        internal static void Death(GameSnapshot s) { Raise(OnPlayerDeath, s); }
        internal static void Won(GameSnapshot s) { Raise(OnGameWon, s); }
        internal static void HuntStarted(GameSnapshot s) { Raise(OnHuntStarted, s); }
        internal static void HuntEnded(GameSnapshot s) { Raise(OnHuntEnded, s); }
        internal static void Sack(int n, GameSnapshot s) { RaiseCount(OnSackCollected, n, s); }
        internal static void EyeCollected(int n, GameSnapshot s) { RaiseCount(OnEyeCollected, n, s); }
        internal static void EyeUsed(int n, GameSnapshot s) { RaiseCount(OnEyeUsed, n, s); }
        internal static void Ended(GameEndReason reason, GameSnapshot s)
        { Dispatch<EndHandler>(OnGameEnded, delegate(EndHandler h) { h(reason, s); }); }
        internal static void SceneChanged(string oldScene, string scene)
        { Dispatch<SceneHandler>(OnSceneChanged, delegate(SceneHandler h) { h(oldScene, scene); }); }
        internal static void DifficultyChanged(int oldValue, int value)
        { Dispatch<DifficultyHandler>(OnDifficultyChanged, delegate(DifficultyHandler h) { h(oldValue, value); }); }
    }

    public static class Game
    {
        internal static GameEnvironment CurrentEnvironment;
        internal static GameSnapshot CurrentSnapshot;
        internal static bool Running;
        public static GameSnapshot Snapshot { get { return CurrentSnapshot; } }
        public static bool IsRunning { get { return Running; } }
        public static bool IsInGame { get { return CurrentEnvironment != null; } }
        public static GameEnvironment SceneEnvironment { get { return CurrentEnvironment; } }
        public static string SceneName { get { return Application.loadedLevelName; } }
        public static int Difficulty
        {
            get { object d = GameEnvironment.difficulty; return d is int && (int)d >= 0 && (int)d <= 2 ? (int)d : 1; }
        }
        public static void SetDifficulty(int value)
        {
            if (value < 0 || value > 2) throw new ArgumentOutOfRangeException("value");
            if (IsInGame || SceneName == "Game") throw new InvalidOperationException("Set difficulty outside the Game scene");
            GameEnvironment.difficulty = value;
        }
    }

    public static class Player
    {
        public static GameObject Object
        {
            get
            {
                Girl girl = Monster.Behaviour;
                if (girl != null && girl.player != null) return girl.player;
                GameEnvironment env = Game.SceneEnvironment;
                if (env == null) return null;
                return GameObject.FindGameObjectWithTag("Player");
            }
        }
        public static CharacterMotor Motor { get { GameObject p = Object; return p == null ? null : (CharacterMotor)p.GetComponent(typeof(CharacterMotor)); } }
        public static FootSteps Footsteps { get { GameObject p = Object; return p == null ? null : (FootSteps)p.GetComponent(typeof(FootSteps)); } }
        public static int Stamina { get { return FootSteps.energy; } }
        public static bool TrySetStamina(int value)
        { if (!Game.IsRunning || Footsteps == null) return false; FootSteps.energy = Mathf.Clamp(value, 0, 100); return true; }
        public static bool TryGetPosition(out Vector3 value)
        { GameObject p = Object; value = p == null ? Vector3.zero : p.transform.position; return p != null; }
        public static bool TryGetVelocity(out Vector3 value)
        { GameObject p = Object; CharacterController c = p == null ? null : (CharacterController)p.GetComponent(typeof(CharacterController)); value = c == null ? Vector3.zero : c.velocity; return c != null; }
        public static bool TryGetMovementLimit(out float value)
        { CharacterMotor m = Motor; value = m == null || m.movement == null ? 0f : m.movement.maxForwardSpeed; return m != null && m.movement != null; }
    }

    public static class Monster
    {
        public static GameObject Object { get { GameEnvironment e = Game.SceneEnvironment; return e == null ? null : e.girl; } }
        public static Girl Behaviour { get { GameObject g = Object; return g == null ? null : (Girl)g.GetComponent(typeof(Girl)); } }
        public static AIPath Controller { get { GameObject g = Object; return g == null ? null : (AIPath)g.GetComponent(typeof(AIPath)); } }
        public static bool TryGetPosition(out Vector3 value)
        { GameObject g = Object; value = g == null ? Vector3.zero : g.transform.position; return g != null; }
        public static bool TryGetTarget(out Vector3 value)
        { AIPath ai = Controller; value = ai == null ? Vector3.zero : ai.target; return ai != null; }
        public static bool TryGetSpeed(out float value)
        { AIPath ai = Controller; value = ai == null ? 0f : ai.speed; return ai != null; }
        public static bool TrySetSpeed(float value)
        { AIPath ai = Controller; if (!Game.IsRunning || ai == null || value < 0f || float.IsNaN(value) || float.IsInfinity(value)) return false; ai.speed = value; return true; }
        public static bool IsHunting { get { AIPath ai = Controller; return ai != null && ai.enabled && ai.isHunting && Game.IsRunning; } }
    }

    public static class World
    {
        private static GameObject[] Empty() { return new GameObject[0]; }
        public static GameObject[] GetRemainingSacks()
        {
            if (!Game.IsInGame || GameEnvironment.sacks == null) return Empty();
            List<GameObject> list = new List<GameObject>();
            foreach (GameObject g in GameEnvironment.sacks) if (g != null && g.activeInHierarchy) list.Add(g);
            return list.ToArray();
        }
        public static GameObject[] GetRemainingEyes()
        {
            if (!Game.IsInGame) return Empty();
            List<GameObject> list = new List<GameObject>();
            foreach (string tag in new string[] { "eye0", "eye1", "eye2" }) list.AddRange(GameObject.FindGameObjectsWithTag(tag));
            return list.ToArray();
        }
        public static GameObject[] GetActiveKeys() { return Game.IsInGame ? GameObject.FindGameObjectsWithTag("key") : Empty(); }
        public static Door[] GetActiveDoors()
        {
            if (!Game.IsInGame) return new Door[0];
            UObj[] objects = UObj.FindObjectsOfType(typeof(Door));
            List<Door> list = new List<Door>();
            foreach (UObj obj in objects) { Door door = obj as Door; if (door != null) list.Add(door); }
            return list.ToArray();
        }
    }

    public sealed class ApiHost : MonoBehaviour
    {
        private string scene;
        private bool sceneReloaded, haveDifficulty;
        private int difficulty;
        private GameSnapshot last;
        private float elapsed;
        private float nextSearch, nextError;
        public void OnLevelWasLoaded(int level) { sceneReloaded = true; }
        public void LateUpdate()
        {
            try { Tick(); }
            catch (Exception ex)
            {
                if (Time.realtimeSinceStartup >= nextError) { nextError = Time.realtimeSinceStartup + 5f; API.Error(ex); }
            }
        }
        private void Finish(GameEndReason reason, GameSnapshot s)
        {
            if (!Game.Running) return;
            Game.Running = false;
            if (reason == GameEndReason.Death) API.Death(s);
            if (reason == GameEndReason.Victory) API.Won(s);
            API.Ended(reason, s);
        }
        private void Tick()
        {
            string now = Application.loadedLevelName;
            if (sceneReloaded || scene != now)
            {
                string old = scene;
                scene = now; sceneReloaded = false;
                if (Game.Running && last != null)
                {
                    if (last.IsHunting) API.HuntEnded(last);
                    // Game flags survive a transition to a non-game scene.
                    GameEndReason reason = GameEndReason.LeftScene;
                    if (now != "Game")
                    {
                        if (GameEnvironment.isDead) reason = GameEndReason.Death;
                        else if (GameEnvironment.isWin) reason = GameEndReason.Victory;
                    }
                    Finish(reason, last);
                }
                Game.CurrentEnvironment = null; Game.CurrentSnapshot = null; last = null; nextSearch = 0f;
                API.SceneChanged(old, now);
            }
            int diff = Game.Difficulty;
            if (haveDifficulty && diff != difficulty) { int old = difficulty; difficulty = diff; API.DifficultyChanged(old, diff); }
            else { difficulty = diff; haveDifficulty = true; }
            if (now != "Game") return;
            if (Game.CurrentEnvironment == null)
            {
                if (Time.realtimeSinceStartup < nextSearch) return;
                nextSearch = Time.realtimeSinceStartup + 0.2f;
                Game.CurrentEnvironment = (GameEnvironment)UObj.FindObjectOfType(typeof(GameEnvironment));
                if (Game.CurrentEnvironment == null) return;
                elapsed = 0f;
                last = new GameSnapshot(Game.CurrentEnvironment, elapsed);
                Game.CurrentSnapshot = last; Game.Running = true;
                API.Started(last);
                if (last.IsHunting) API.HuntStarted(last);
                if (last.IsDead || last.IsWin) Finish(last.IsDead ? GameEndReason.Death : GameEndReason.Victory, last);
                return;
            }
            if (!Game.Running) return;
            if (!PauseMenu.isPaused && Time.timeScale != 0f) elapsed += Time.deltaTime;
            GameSnapshot current = new GameSnapshot(Game.CurrentEnvironment, elapsed);
            GameSnapshot previous = last;
            last = current; Game.CurrentSnapshot = current;
            int eyes = Math.Max(0, current.EyesCollected - previous.EyesCollected);
            API.Sack(current.Sacks - previous.Sacks, current);
            API.EyeCollected(eyes, current);
            API.EyeUsed(previous.EyesAvailable + eyes - current.EyesAvailable, current);
            if (previous.IsHunting != current.IsHunting)
            { if (current.IsHunting) API.HuntStarted(current); else API.HuntEnded(current); }
            if (current.IsDead || current.IsWin) Finish(current.IsDead ? GameEndReason.Death : GameEndReason.Victory, current);
        }
    }

    public sealed class ModConfig
    {
        private readonly string path;
        private readonly string id;
        private readonly Dictionary<string, string> values = new Dictionary<string, string>();
        public ModConfig(string modId)
        {
            if (string.IsNullOrEmpty(modId)) throw new ArgumentException("Empty mod ID");
            foreach (char c in modId) if (!(c >= 'a' && c <= 'z') && !(c >= 'A' && c <= 'Z') && !(c >= '0' && c <= '9') && c != '-' && c != '_') throw new ArgumentException("Invalid mod ID");
            string root = IOPath.Combine(IOPath.GetDirectoryName(Application.dataPath), "Config");
            id = modId; Directory.CreateDirectory(root); path = IOPath.Combine(root, modId + ".cfg");
            Reload();
        }
        public void Reload()
        {
            values.Clear();
            if (!File.Exists(path)) return;
            foreach (string line in File.ReadAllLines(path))
            {
                if (line.TrimStart().StartsWith("#")) continue;
                int i = line.IndexOf('='); if (i <= 0) continue;
                values[line.Substring(0, i).Trim()] = line.Substring(i + 1);
            }
        }
        public string GetString(string key, string fallback) { string v; return values.TryGetValue(key, out v) ? v : fallback; }
        public bool GetBool(string key, bool fallback) { bool v; return bool.TryParse(GetString(key, ""), out v) ? v : fallback; }
        public int GetInt(string key, int fallback) { int v; return int.TryParse(GetString(key, ""), NumberStyles.Integer, CultureInfo.InvariantCulture, out v) ? v : fallback; }
        public float GetFloat(string key, float fallback) { float v; return float.TryParse(GetString(key, ""), NumberStyles.Float, CultureInfo.InvariantCulture, out v) ? v : fallback; }
        public void SetString(string key, string value)
        {
            if (string.IsNullOrEmpty(key) || key.Trim() != key || key.StartsWith("#") || key.IndexOfAny(new char[] {'=', '\r', '\n'}) >= 0) throw new ArgumentException("Invalid key");
            if (value == null || value.IndexOfAny(new char[] {'\r', '\n'}) >= 0) throw new ArgumentException("Invalid value");
            values[key] = value;
        }
        public void SetBool(string key, bool value) { SetString(key, value.ToString()); }
        public void SetInt(string key, int value) { SetString(key, value.ToString(CultureInfo.InvariantCulture)); }
        public void SetFloat(string key, float value) { SetString(key, value.ToString(CultureInfo.InvariantCulture)); }
        public void Save()
        {
            List<string> keys = new List<string>(values.Keys); keys.Sort(StringComparer.Ordinal);
            List<string> lines = new List<string>();
            foreach (string key in keys) lines.Add(key + "=" + values[key]);
            File.WriteAllLines(path, lines.ToArray());
            API.NotifyConfigChanged(id);
        }
    }
}
