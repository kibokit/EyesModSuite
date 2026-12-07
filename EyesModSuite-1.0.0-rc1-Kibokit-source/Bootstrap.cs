using System;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using UnityEngine;
using EyesModAPI;

[assembly: AssemblyCompany("Kibokit")]
[assembly: AssemblyTitle("Eyes Mod API Bootstrap")]
[assembly: AssemblyFileVersion("0.2.0.0")]
namespace EyesMod
{
    public static class EntryPoint
    {
        public static void Initialize()
        {
            // Load explicitly, so the existing loader need not know about API dependencies.
            Assembly.LoadFrom(Path.Combine(Path.Combine(Application.dataPath, "Managed"), "EyesModAPI.dll"));
            StartAPI();
        }
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void StartAPI()
        {
            API.Initialize();
            ModConfig cfg = new ModConfig("EyesModAPI-Diagnostics");
            bool enabled = cfg.GetBool("Enabled", true);
            bool visible = cfg.GetBool("Overlay", true);
            cfg.SetBool("Enabled", enabled); cfg.SetBool("Overlay", visible); cfg.Save();

            GameObject root = new GameObject("EyesModAPI.Diagnostics");
            UnityEngine.Object.DontDestroyOnLoad(root);
            Diagnostics demo = (Diagnostics)root.AddComponent(typeof(Diagnostics));
            demo.Enabled = enabled; demo.Visible = enabled && visible;
            Debug.Log("[EyesAPI-Demo] Ready (F7 toggles overlay)");
        }
    }

    public sealed class Diagnostics : MonoBehaviour
    {
        public bool Visible = true;
        public bool Enabled = true;
        private string lastEvent = "Waiting for game";
        private void Report(string message) { lastEvent = message; if(Enabled) Debug.Log("[EyesAPI-Demo] " + message); }
        private void ConfigChanged(string id)
        {
            if(id != "EyesModAPI-Diagnostics") return;
            ModConfig cfg = new ModConfig(id); Enabled=cfg.GetBool("Enabled",true); Visible=Enabled&&cfg.GetBool("Overlay",true);
        }
        public void Awake()
        {
            API.OnConfigChanged += ConfigChanged;
            API.OnSceneChanged += SceneChanged; API.OnDifficultyChanged += DifficultyChanged;
            API.OnGameStarted += Started; API.OnGameEnded += Ended;
            API.OnPlayerDeath += Death; API.OnGameWon += Won;
            API.OnSackCollected += Sack; API.OnEyeCollected += EyeCollected; API.OnEyeUsed += EyeUsed;
            API.OnHuntStarted += HuntStarted; API.OnHuntEnded += HuntEnded;
        }
        public void OnDestroy()
        {
            API.OnConfigChanged -= ConfigChanged;
            API.OnSceneChanged -= SceneChanged; API.OnDifficultyChanged -= DifficultyChanged;
            API.OnGameStarted -= Started; API.OnGameEnded -= Ended;
            API.OnPlayerDeath -= Death; API.OnGameWon -= Won;
            API.OnSackCollected -= Sack; API.OnEyeCollected -= EyeCollected; API.OnEyeUsed -= EyeUsed;
            API.OnHuntStarted -= HuntStarted; API.OnHuntEnded -= HuntEnded;
        }
        private void SceneChanged(string oldScene, string current) { Report("Scene: " + (oldScene ?? "<startup>") + " -> " + current); }
        private void DifficultyChanged(int oldValue, int current) { Report("Difficulty: " + oldValue + " -> " + current); }
        private void Started(GameSnapshot s) { Report("Game started; target=" + s.RequiredSacks + "; difficulty=" + s.Difficulty); }
        private void Ended(GameEndReason reason, GameSnapshot s) { Report("Game ended: " + reason + "; sacks=" + s.Sacks + "; seconds=" + s.ElapsedSeconds.ToString("0.0")); }
        private void Death(GameSnapshot s) { Report("Player died"); }
        private void Won(GameSnapshot s) { Report("Game won"); }
        private void Sack(int n, GameSnapshot s) { Report("Sack collected +" + n + " (" + s.Sacks + "/" + s.RequiredSacks + ")"); }
        private void EyeCollected(int n, GameSnapshot s) { Report("Eye collected +" + n + " (available=" + s.EyesAvailable + ")"); }
        private void EyeUsed(int n, GameSnapshot s) { Report("Eye used " + n + " (available=" + s.EyesAvailable + ")"); }
        private void HuntStarted(GameSnapshot s) { Report("Hunt started"); }
        private void HuntEnded(GameSnapshot s) { Report("Hunt ended"); }
        public void Update() { if (Enabled && Input.GetKeyDown(KeyCode.F7)) Visible = !Visible; }
        private void Line(int index, string value) { GUI.Label(new Rect(20, 33 + index * 19, 315, 20), value); }
        public void OnGUI()
        {
            if (!Visible) return;
            GUI.Box(new Rect(8, 8, 340, 244), "Eyes Mod API " + API.Version);
            GameSnapshot s = Game.Snapshot;
            Line(0, "Scene: " + Game.SceneName + " | F7: toggle");
            Line(1, "Difficulty: " + Game.Difficulty + " | Running: " + Game.IsRunning);
            if (s != null)
            {
                Line(2, "Sacks: " + s.Sacks + "/" + s.RequiredSacks + " | Eyes: " + s.EyesAvailable);
                Line(3, "Stamina: " + s.Stamina + " | Hunt: " + s.IsHunting);
                float speed; Line(4, "Monster speed: " + (Monster.TryGetSpeed(out speed) ? speed.ToString("0.00") : "n/a"));
                Vector3 p; Line(5, "Player: " + (Player.TryGetPosition(out p) ? p.ToString() : "n/a"));
                Line(6, "Paused: " + s.IsPaused + " | Eye view: " + s.IsViewingMonster);
                Line(7, "Time: " + s.ElapsedSeconds.ToString("0.0") + " s");
            }
            else Line(2, "Start a game to inspect live state.");
            Line(9, lastEvent);
        }
    }
}
