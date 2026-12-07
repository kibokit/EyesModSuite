using System;
using System.IO;
using System.Reflection;
using System.Text;
using System.Globalization;

using System.Collections.Generic;
using UnityEngine;
using UObj = UnityEngine.Object;
using IOPath = System.IO.Path;

[assembly: System.Reflection.AssemblyVersion("0.5.0.0")]
[assembly: System.Reflection.AssemblyTitle("Eyes Mod Manager")]
[assembly: System.Reflection.AssemblyCompany("Kibokit")]
[assembly: System.Reflection.AssemblyCopyright("Kibokit")]

namespace EyesMod
{
    public static class EntryPoint
    {
        public static void Initialize()
        {
            if (ModManager.Instance != null) return;
            GameObject root = new GameObject("EyesModManager");
            UObj.DontDestroyOnLoad(root);
            ModManager component = (ModManager)root.AddComponent(typeof(ModManager));
            if (component == null) { UObj.Destroy(root); throw new InvalidOperationException("Could not attach manager"); }
            Debug.Log("[EyesModManager] Ready v0.5.0 (Kibokit / settings / F6)");
        }
    }

    public sealed class ModManager : MonoBehaviour
    {
        public static ModManager Instance;
        private class ModRow
        {
            public string Name, Status, Title, Version, Author, Description;
            public bool Protected, Desired;
            public string SchemaPath, Depends="", Api="", Libraries="", Order="0";
        }
        private readonly List<ModRow> rows = new List<ModRow>();
        private readonly List<UICamera> suspended = new List<UICamera>();
        private bool visible;
        private GameObject nativeButton;
        private UILabel nativeLabel, nativeSource;
        private Camera nativeCamera;
        private Color nativeColor;
        private bool nativeOpenRequested, nativeWarning;
        private float nextNativeAttempt;
        private Vector2 scroll = Vector2.zero;
        private string message = "";
        private string modsPath, disabledPath, configPath;
        private Texture2D pixel;
        private GUIStyle heading, small, normal, description, centered;
        private bool fontWarning;
        private readonly BetterList<Vector3> fontVerts = new BetterList<Vector3>();
        private readonly BetterList<Vector2> fontUVs = new BetterList<Vector2>();
        private readonly BetterList<Color32> fontColors = new BetterList<Color32>();
        private string LoaderVersion { get { return AppDomain.CurrentDomain.GetData("EyesModLoader.Version") as string ?? "legacy"; } }
        private bool SupportsManagement { get { return LoaderVersion == "0.2.0" || LoaderVersion == "0.3.0"; } }
        private bool SafeMode { get { return object.Equals(AppDomain.CurrentDomain.GetData("EyesModLoader.SafeMode"),true); } }
        private ModRow details;
        private Vector2 detailScroll;
        private bool IsMenu { get { return Application.loadedLevelName == "Menu"; } }
        public void Awake()
        {
            Instance = this;
            string root = IOPath.GetDirectoryName(Application.dataPath);
            modsPath = IOPath.Combine(root, "Mods");
            configPath = IOPath.Combine(root, "Config");
            disabledPath = IOPath.Combine(configPath, "DisabledMods");
        }
        public void Update()
        {
            if (!IsMenu) { if (visible) Close(); ClearNativeButton(); return; }
            if (visible && editing != null && (capturing != null || captureFrame == Time.frameCount)) { nativeOpenRequested = false; return; }
            if (Input.GetKeyDown(KeyCode.F6)) { if (visible) Close(); else Open(); }
            else if (visible && Input.GetKeyDown(KeyCode.Escape)) { if (editing != null) LeaveSettings(); else if(details != null) details=null; else Close(); }
            else if (nativeOpenRequested && !visible) Open();
            nativeOpenRequested = false;
        }
        public void OnLevelWasLoaded(int level) { if (visible) Close(); ClearNativeButton(); }
        public void OnDisable() { Close(); ClearNativeButton(); }
        public void OnDestroy() { Close(); ClearNativeButton(); if (pixel != null) UObj.Destroy(pixel); if (Instance == this) Instance = null; }

        private void ClearNativeButton()
        {
            if (nativeButton != null) UObj.Destroy(nativeButton);
            nativeButton = null; nativeLabel = null; nativeSource = null; nativeCamera = null;
            nativeOpenRequested = false; nativeWarning = false; nextNativeAttempt = 0f;
        }
        private int LabelPriority(UILabel label)
        {
            string text = NGUITools.StripSymbols(label.text).Trim().ToLowerInvariant();
            if (text == "play") return 0;
            if (text == "quit" || text == "exit") return 1;
            if (text == "difficulty") return 2;
            if (text == "credits") return 3;
            if (text == "options") return 4;
            return 100;
        }
        private bool FindNativeSource(out UILabel source, out Camera camera)
        {
            source = null; camera = null; int best = 100;
            foreach (UILabel candidate in NGUITools.FindActive<UILabel>())
            {
                if (candidate == null || !candidate.enabled || !NGUITools.GetActive(candidate.gameObject) || candidate.font == null || !candidate.isVisible || string.IsNullOrEmpty(candidate.text)) continue;
                int priority = LabelPriority(candidate);
                if (priority >= best) continue;
                UIPanel panel = candidate.panel;
                if (panel == null || panel.clipping != UIDrawCall.Clipping.None) continue;
                UICamera events = UICamera.FindCameraForLayer(candidate.gameObject.layer);
                if (events == null || !events.enabled || !events.useMouse || events.cachedCamera == null) continue;
                source = candidate; camera = events.cachedCamera; best = priority;
            }
            return source != null;
        }
        private void CreateNativeButton(UILabel source, Camera camera)
        {
            // Create a fresh NGUI widget rather than cloning navigation scripts from Play/Quit.
            UIPanel panel = source.panel;
            int depth = NGUITools.CalculateNextDepth(panel.gameObject);
            nativeSource = source; nativeCamera = camera;
            nativeButton = NGUITools.AddChild(panel.gameObject);
            nativeButton.name = "EyesModsButton";
            nativeButton.layer = source.gameObject.layer;
            nativeLabel = NGUITools.AddChild<UILabel>(nativeButton);
            nativeLabel.gameObject.name = "ModsLabel";
            nativeLabel.font = source.font;
            nativeLabel.text = "Mods";
            nativeLabel.supportEncoding = source.supportEncoding;
            nativeLabel.symbolStyle = source.symbolStyle;
            nativeLabel.lineWidth = 0;
            nativeLabel.maxLineCount = 1;
            nativeLabel.effectStyle = source.effectStyle;
            nativeLabel.effectColor = source.effectColor;
            nativeLabel.effectDistance = source.effectDistance;
            nativeLabel.pivot = UIWidget.Pivot.BottomLeft;
            nativeLabel.depth = depth;
            nativeColor = source.color;
            nativeLabel.color = nativeColor;
            Vector3 a = source.transform.lossyScale, b = nativeButton.transform.lossyScale;
            nativeLabel.transform.localScale = new Vector3(Mathf.Abs(a.x / b.x) * .8f, Mathf.Abs(a.y / b.y) * .8f, 1f);
            nativeButton.transform.rotation = source.transform.rotation;
            PositionNativeButton();
            // The same NGUI collider bounds algorithm, with a small non-zero thickness.
            Bounds bounds = NGUIMath.CalculateRelativeWidgetBounds(nativeButton.transform);
            BoxCollider hit = (BoxCollider)nativeButton.AddComponent(typeof(BoxCollider));
            hit.isTrigger = true;
            hit.center = bounds.center + Vector3.back * ((depth + 1) * 0.25f);
            hit.size = new Vector3(bounds.size.x + 12f, bounds.size.y + 8f, 0.1f);
            UIEventListener listener = UIEventListener.Get(nativeButton);
            listener.onClick = NativeClick;
            listener.onHover = NativeHover;
            Debug.Log("[EyesModManager] Native Mods button created from: " + source.text + " (font: " + source.font.name + ")");
        }
        private void PositionNativeButton()
        {
            if (nativeButton == null || nativeCamera == null || nativeSource == null) return;
            Vector3 sourceScreen = nativeCamera.WorldToScreenPoint(nativeSource.transform.position);
            Rect r = nativeCamera.pixelRect;
            float margin = Mathf.Max(22f, r.height * .045f);
            nativeButton.transform.position = nativeCamera.ScreenToWorldPoint(new Vector3(r.xMin + margin, r.yMin + margin, sourceScreen.z));
        }
        private void NativeClick(GameObject go) { if (IsMenu && !visible) nativeOpenRequested = true; }
        private void NativeHover(GameObject go, bool over)
        {
            if (nativeLabel != null)
            {
                Color hover = (nativeColor.r > .9f && nativeColor.g > .9f && nativeColor.b > .9f)
                    ? new Color(1f, .72f, .72f, nativeColor.a)
                    : new Color(1f, 1f, 1f, nativeColor.a);
                nativeLabel.color = over ? hover : nativeColor;
            }
        }
        public void LateUpdate()
        {
            if (!IsMenu || visible) return;
            try
            {
                if (nativeButton != null && (nativeSource == null || nativeCamera == null)) ClearNativeButton();
                if (nativeButton == null)
                {
                    if (Time.realtimeSinceStartup < nextNativeAttempt) return;
                    nextNativeAttempt = Time.realtimeSinceStartup + 1f;
                    UILabel source; Camera camera;
                    if (!FindNativeSource(out source, out camera))
                    {
                        if (!nativeWarning) { nativeWarning = true; Debug.LogWarning("[EyesModManager] Waiting for a main-menu NGUI label. F6 remains available."); }
                        return;
                    }
                    CreateNativeButton(source, camera);
                }
                bool show = nativeSource.enabled && NGUITools.GetActive(nativeSource.gameObject) && nativeSource.isVisible;
                if (show != NGUITools.GetActive(nativeButton)) NGUITools.SetActiveSelf(nativeButton, show);
                if (show) PositionNativeButton();
            }
            catch (Exception ex)
            {
                ClearNativeButton(); nextNativeAttempt = Time.realtimeSinceStartup + 5f;
                Debug.LogError("[EyesModManager] Native button: " + ex);
            }
        }
        private void Open()
        {
            message = ""; scroll = Vector2.zero; Refresh();
            // Prevent the underlying NGUI menu from receiving clicks while the manager is open.
            try
            {
                foreach (UObj obj in UObj.FindObjectsOfType(typeof(UICamera)))
                {
                    UICamera camera = obj as UICamera;
                    if (camera != null && camera.enabled) { suspended.Add(camera); camera.enabled = false; }
                }
                visible = true;
            }
            catch (Exception ex) { Close(); Debug.LogError("[EyesModManager] Open: " + ex); }
        }
        private void Close()
        {
            visible = false; details=null;
            LeaveSettings();
            foreach (UICamera camera in suspended) if (camera != null) camera.enabled = true;
            suspended.Clear();
        }
        private string Marker(string name) { return IOPath.Combine(disabledPath, name + ".disabled"); }
        private void Refresh()
        {
            rows.Clear();
            try
            {
                Directory.CreateDirectory(modsPath);
                string[] files = Directory.GetFiles(modsPath, "*.dll");
                Array.Sort(files, StringComparer.OrdinalIgnoreCase);
                foreach (string file in files)
                {
                    ModRow r = new ModRow();
                    r.Name = IOPath.GetFileName(file);
                    r.Protected = string.Equals(r.Name, "EyesModManager.dll", StringComparison.OrdinalIgnoreCase) || string.Equals(r.Name, "EyesModAPIBootstrap.dll", StringComparison.OrdinalIgnoreCase);
                    r.Status = AppDomain.CurrentDomain.GetData("EyesModLoader.Status:" + r.Name.ToLowerInvariant()) as string;
                    if (r.Status == null) r.Status = SupportsManagement ? "Not processed" : "Unknown (old loader)";
                    r.Desired = r.Protected || !File.Exists(Marker(r.Name));
                    ReadMetadata(r, file);
                    string schema = IOPath.ChangeExtension(file, ".modsettings");
                    if (File.Exists(schema)) r.SchemaPath = schema;
                    rows.Add(r);
                }
            }
            catch (Exception ex) { message = "Refresh failed: " + ex.Message; Debug.LogError("[EyesModManager] " + ex); }
        }
        private void ReadMetadata(ModRow r, string file)
        {
            r.Title = IOPath.GetFileNameWithoutExtension(r.Name);
            r.Author = "Not specified"; r.Version = "Unknown"; r.Description = "No description provided.";
            if (string.Equals(r.Name, "EyesModManager.dll", StringComparison.OrdinalIgnoreCase))
            { r.Author = "Kibokit"; r.Title = "Eyes Mod Manager"; r.Version = "0.5.0"; r.Description = "Manage installed mods and edit their configuration."; }
            else if (string.Equals(r.Name, "EyesModAPIBootstrap.dll", StringComparison.OrdinalIgnoreCase))
            { r.Author = "Kibokit"; r.Title = "Eyes Mod API"; r.Version = "0.2.0"; r.Description = "Core game events and access to player, monster and world data."; }
            else if (string.Equals(r.Name, "EyesTestMod.dll", StringComparison.OrdinalIgnoreCase))
            { r.Author = "Kibokit"; r.Title = "Eyes Test Mod"; r.Version = "0.1"; r.Description = "FPS, scene and uptime overlay. Toggle with F8."; }
            else
            {
                // Read assembly identity without loading or running disabled mods.
                try { AssemblyName an = AssemblyName.GetAssemblyName(file); if (an.Version != null) r.Version = an.Version.ToString(); }
                catch (Exception) { }
            }
            try
            {
                string metadata = IOPath.ChangeExtension(file, ".modinfo");
                if (!File.Exists(metadata)) return;
                if (new FileInfo(metadata).Length > 32768) throw new IOException("Metadata exceeds 32 KiB");
                foreach (string raw in File.ReadAllLines(metadata, Encoding.UTF8))
                {
                    string line = raw.Trim();
                    if (line.Length == 0 || line.StartsWith("#") || line.StartsWith(";")) continue;
                    int eq = line.IndexOf('='); if (eq <= 0) continue;
                    string key = line.Substring(0, eq).Trim().ToLowerInvariant();
                    string val = line.Substring(eq + 1).Trim(); if (val.Length == 0) continue;
                    if (key == "name") r.Title = Short(val, 100);
                    else if (key == "version") r.Version = Short(val, 40);
                    else if (key == "author") r.Author = Short(val, 100);
                    else if (key == "description") r.Description = Short(val, 600);
                    else if (key == "depends") r.Depends = Short(val, 1000);
                    else if (key == "api") r.Api = Short(val, 100);
                    else if (key == "libraries") r.Libraries = Short(val, 1000);
                    else if (key == "order") r.Order = Short(val, 30);
                }
            }
            catch (Exception ex) { Debug.LogWarning("[EyesModManager] Metadata " + r.Name + ": " + ex.Message); }
        }
        private void Toggle(ModRow r)
        {
            if (!SupportsManagement || r.Protected) return;
            try
            {
                Directory.CreateDirectory(disabledPath);
                string marker = Marker(r.Name);
                if (r.Desired) File.WriteAllText(marker, "Disabled by Eyes Mod Manager\r\n");
                else File.Delete(marker);
                r.Desired = !r.Desired;
                message = "Saved: " + r.Name + ". Restart Eyes to apply.";
                Debug.Log("[EyesModManager] " + message);
            }
            catch (Exception ex) { message = "Save failed: " + ex.Message; Debug.LogError("[EyesModManager] " + ex); }
        }
        private void PrepareStyles()
        {
            if (pixel == null)
            {
                pixel = new Texture2D(1, 1);
                pixel.SetPixel(0, 0, Color.white);
                pixel.Apply();
            }
            if (heading == null)
            {
                heading = new GUIStyle(GUI.skin.label); heading.fontSize = 23; heading.normal.textColor = Color.white;
                normal = new GUIStyle(GUI.skin.label); normal.fontSize = 15; normal.normal.textColor = Color.white;
                small = new GUIStyle(GUI.skin.label); small.fontSize = 13; small.normal.textColor = Color.white;
                description = new GUIStyle(normal); description.fontSize = 14; description.wordWrap = true; description.clipping = TextClipping.Clip;
                centered = new GUIStyle(heading); centered.alignment = TextAnchor.MiddleCenter;
            }
        }
        private void Fill(Rect r, Color c)
        {
            Color old = GUI.color; GUI.color = c; GUI.DrawTexture(r, pixel); GUI.color = old;
        }
        private void Text(Rect r, string text, GUIStyle style, Color c)
        {
            Color old = GUI.contentColor; GUI.contentColor = c; GUI.Label(r, text, style); GUI.contentColor = old;
        }
        private string Short(string s, int max) { return s.Length <= max ? s : s.Substring(0, max - 3) + "..."; }
        // Original NGUI bitmap glyphs are drawn directly from the game's atlas.
        // Metadata uses a readable system font so arbitrary Unicode is supported.
        private bool DrawNativeText(Rect r, string text, float size, Color color, bool center)
        {
            UIFont f = nativeSource != null ? nativeSource.font : null;
            if (f == null) return false;
            try
            {
                for (int i=0; i<16 && f.replacement != null && f.replacement != f; i++) f = f.replacement;
                if (f.UseDynamicFont && f.dynamicFont != null)
                {
                    GUIStyle style = new GUIStyle(centered);
                    style.font = f.dynamicFont; style.fontSize = Mathf.RoundToInt(size);
                    style.alignment = center ? TextAnchor.MiddleCenter : TextAnchor.MiddleLeft;
                    Text(r, text, style, color); return true;
                }
                if (f.texture == null || f.bmFont == null || !f.bmFont.isValid) return false;
                foreach (char c in text) if (c != ' ' && f.bmFont.GetGlyph((int)c) == null) return false;
                if (Event.current.type != EventType.Repaint) return true;
                fontVerts.Clear(); fontUVs.Clear(); fontColors.Clear();
                f.Print(text, (Color32)Color.white, fontVerts, fontUVs, fontColors, false, UIFont.SymbolStyle.None, UIFont.Alignment.Left, 0, false);
                if (fontVerts.size == 0) return false;
                float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
                for (int i = 0; i < fontVerts.size; i++)
                { Vector3 v = fontVerts[i]; minX = Mathf.Min(minX, v.x); maxX = Mathf.Max(maxX, v.x); minY = Mathf.Min(minY, v.y); maxY = Mathf.Max(maxY, v.y); }
                float scale = Mathf.Min(size, (r.width - 4f) / Mathf.Max(.01f, maxX-minX));
                scale = Mathf.Min(scale, (r.height - 4f) / Mathf.Max(.01f, maxY-minY));
                float x = r.x + (center ? (r.width-(maxX-minX)*scale)*.5f : 2f) - minX*scale;
                float y = r.y + (r.height-(maxY-minY)*scale)*.5f + maxY*scale;
                Color old = GUI.color;
                try
                {
                    GUI.color = color;
                    for (int i=0; i+3<fontVerts.size; i+=4)
                    {
                        Vector3 tr=fontVerts[i], bl=fontVerts[i+2]; Vector2 a=fontUVs[i], b=fontUVs[i+2];
                        GUI.DrawTextureWithTexCoords(new Rect(x+bl.x*scale,y-tr.y*scale,(tr.x-bl.x)*scale,(tr.y-bl.y)*scale), f.texture, new Rect(b.x,b.y,a.x-b.x,a.y-b.y));
                    }
                }
                finally { GUI.color=old; }
                return true;
            }
            catch (Exception ex)
            { if (!fontWarning) { fontWarning=true; Debug.LogWarning("[EyesModManager] Native window font fallback: " + ex.Message); } return false; }
        }
        private void GameText(Rect r, string text, float size, Color color, bool center)
        {
            if (!DrawNativeText(r,text,size,color,center)) { GUIStyle fallback = new GUIStyle(center ? centered : heading); fallback.fontSize = Mathf.RoundToInt(Mathf.Min(size, 32f)); fallback.clipping=TextClipping.Clip; Text(r,text,fallback,color); }
        }
        private void Frame(Rect r, Color color, float t)
        {
            Fill(new Rect(r.x+8,r.y,r.width-16,t),color); Fill(new Rect(r.x+8,r.yMax-t,r.width-16,t),color);
            Fill(new Rect(r.x,r.y+8,t,r.height-16),color); Fill(new Rect(r.xMax-t,r.y+8,t,r.height-16),color);
            // Stepped corner details inspired by the game's pause menu.
            for(int i=0;i<4;i++)
            {
                float a=i*2f, b=8f-a;
                Fill(new Rect(r.x+a,r.y+b,3,t),color); Fill(new Rect(r.xMax-a-3,r.y+b,3,t),color);
                Fill(new Rect(r.x+a,r.yMax-b-t,3,t),color); Fill(new Rect(r.xMax-a-3,r.yMax-b-t,3,t),color);
            }
        }
        private bool GameButton(Rect r, string text, bool enabled)
        {
            bool hover=enabled && r.Contains(Event.current.mousePosition);
            Color color=enabled ? (hover ? new Color(.92f,.35f,.35f,1f) : new Color(.87f,.86f,.83f,1f)) : new Color(.45f,.44f,.42f,1f);
            Fill(r,hover ? new Color(.27f,.07f,.07f,.8f) : new Color(.12f,.11f,.11f,.65f));
            Frame(r,color,1.5f);
            bool old=GUI.enabled; GUI.enabled=enabled;
            bool hit=GUI.Button(r,GUIContent.none,GUIStyle.none); GUI.enabled=old;
            GameText(r,text,21f,color,true); return hit;
        }
        // Declarative settings: no code from a mod is executed to display its schema.
        private class Setting
        {
            public string Type, Key, Label, Default, Value, Help;
            public string[] Choices;
            public float Min, Max, Step;
        }
        private ModRow editing;
        private readonly List<Setting> settings = new List<Setting>();
        private string editingFile, settingsMessage = "";
        private Vector2 settingsScroll;
        private Setting capturing, expanded;
        private int captureFrame = -1;
        private bool dirty;
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        private static bool SafeId(string s)
        {
            if (string.IsNullOrEmpty(s) || s.Length > 80) return false;
            foreach (char c in s) if (!(c >= 'a' && c <= 'z') && !(c >= 'A' && c <= 'Z') && !(c >= '0' && c <= '9') && c != '-' && c != '_') return false;
            return true;
        }
        private static bool SafeKey(string s)
        {
            return !string.IsNullOrEmpty(s) && s.Length <= 80 && s.Trim() == s && !s.StartsWith("#") && !s.StartsWith(";") && s.IndexOfAny(new char[] {'=', '\r', '\n'}) < 0;
        }
        private static bool Number(string s, out float value)
        { return float.TryParse(s, NumberStyles.Float, Inv, out value) && !float.IsNaN(value) && !float.IsInfinity(value); }
        private static bool Normalize(Setting f, string input, out string value)
        {
            value = input;
            if (f.Type == "bool") { bool b; if (!bool.TryParse(input, out b)) return false; value = b.ToString(); return true; }
            if (f.Type == "int" || f.Type == "float")
            {
                float n; if (!Number(input, out n) || n < f.Min || n > f.Max) return false;
                if (f.Type == "int") { int integer; if(!int.TryParse(input,NumberStyles.Integer,Inv,out integer)) return false; }
                // Preserve exact typed values; the slider alone snaps to step increments.
                value = f.Type == "int" ? ((int)n).ToString(Inv) : n.ToString("R", Inv); return true;
            }
            if (f.Type == "choice") { foreach (string c in f.Choices) if (c == input) return true; return false; }
            if (f.Type == "key")
            {
                try { KeyCode k = (KeyCode)Enum.Parse(typeof(KeyCode), input, true); if (!Enum.IsDefined(typeof(KeyCode), k)) return false; value = k.ToString(); return true; }
                catch (Exception) { return false; }
            }
            return f.Type == "text" && input.Length <= 256 && input.IndexOfAny(new char[]{'\r','\n'}) < 0;
        }
        private void LeaveSettings()
        {
            editing = null; capturing = null; expanded = null; settings.Clear(); editingFile = null; dirty = false; settingsMessage = "";
        }
        private void OpenSettings(ModRow row)
        {
            LeaveSettings();
            try
            {
                if (new FileInfo(row.SchemaPath).Length > 65536) throw new IOException("Schema exceeds 64 KiB");
                string id = IOPath.GetFileNameWithoutExtension(row.Name);
                Dictionary<string,bool> keys = new Dictionary<string,bool>(StringComparer.Ordinal);
                bool haveId = false;
                int lineNumber=0;
                foreach (string raw in File.ReadAllLines(row.SchemaPath, Encoding.UTF8))
                {
                    lineNumber++;
                    string line = raw.Trim();
                    if (line.Length == 0 || line.StartsWith("#") || line.StartsWith(";")) continue;
                    if (line.StartsWith("config=")) { if(haveId) throw new FormatException("Duplicate config ID"); id=line.Substring(7).Trim(); haveId=true; continue; }
                    string[] parts = line.Split('|');
                    if(parts.Length < 4 || parts.Length > 6) throw new FormatException("Invalid schema line " + lineNumber);
                    for(int i=0;i<parts.Length;i++) parts[i]=parts[i].Trim();
                    Setting f=new Setting(); f.Type=parts[0].ToLowerInvariant(); f.Key=parts[1]; f.Label=parts[2]; f.Default=parts[3];
                    string args=parts.Length>4?parts[4]:""; f.Help=parts.Length>5?Short(parts[5],180):"";
                    if(!SafeKey(f.Key) || keys.ContainsKey(f.Key) || f.Label.Length==0 || f.Label.Length>100) throw new FormatException("Invalid or duplicate setting key at line " + lineNumber);
                    if(f.Type=="int" || f.Type=="float")
                    {
                        string[] range=args.Split(',');
                        if(range.Length!=3 || !Number(range[0],out f.Min) || !Number(range[1],out f.Max) || !Number(range[2],out f.Step) || f.Min>=f.Max || f.Step<=0 || f.Max-f.Min>1000000f || Mathf.Abs(f.Min)>1000000f || Mathf.Abs(f.Max)>1000000f || f.Step>f.Max-f.Min || (f.Max-f.Min)/f.Step>1000000f) throw new FormatException("Invalid slider at line " + lineNumber);
                        if(f.Type=="int" && (f.Min!=Mathf.Round(f.Min) || f.Max!=Mathf.Round(f.Max) || f.Step!=Mathf.Round(f.Step))) throw new FormatException("Integer slider requires integer limits and step");
                    }
                    else if(f.Type=="choice")
                    {
                        f.Choices=args.Split(',');
                        if(f.Choices.Length<2 || f.Choices.Length>16) throw new FormatException("Choice needs 2-16 options");
                        Dictionary<string,bool> options=new Dictionary<string,bool>();
                        for(int i=0;i<f.Choices.Length;i++) { f.Choices[i]=f.Choices[i].Trim(); if(f.Choices[i].Length==0 || f.Choices[i].Length>80 || options.ContainsKey(f.Choices[i])) throw new FormatException("Invalid choice option"); options.Add(f.Choices[i],true); }
                    }
                    else if(f.Type!="bool" && f.Type!="text" && f.Type!="key") throw new FormatException("Unknown type at line " + lineNumber);
                    string normalized; if(!Normalize(f,f.Default,out normalized)) throw new FormatException("Invalid default at line " + lineNumber);
                    f.Default=normalized; f.Value=normalized; keys.Add(f.Key,true); settings.Add(f);
                    if(settings.Count>64) throw new FormatException("Maximum 64 settings per mod");
                }
                if(!SafeId(id) || settings.Count==0) throw new FormatException("Invalid config ID or empty schema");
                editingFile=IOPath.Combine(configPath,id+".cfg");
                Dictionary<string,string> existing=ReadConfig(editingFile);
                int invalid=0;
                foreach(Setting f in settings)
                {
                    string v, normalized;
                    if(existing.TryGetValue(f.Key,out v)) { if(Normalize(f,v,out normalized)) f.Value=normalized; else invalid++; }
                }
                editing=row; settingsScroll=Vector2.zero;
                settingsMessage=invalid==0?"Live-aware mods update on save; others need restart.":"Invalid saved values shown as defaults. Save to repair.";
            }
            catch(Exception ex) { LeaveSettings(); message="Settings error: "+ex.Message; Debug.LogWarning("[EyesModManager] Settings "+row.Name+": "+ex); }
        }
        private static string[] ConfigLines(string path)
        {
            if(!File.Exists(path)) return new string[0];
            if(new FileInfo(path).Length>262144) throw new IOException("Config exceeds 256 KiB");
            return File.ReadAllLines(path,Encoding.UTF8);
        }
        private static string ConfigKey(string line)
        {
            if(line.TrimStart().StartsWith("#") || line.TrimStart().StartsWith(";")) return null;
            int eq=line.IndexOf('='); return eq>0?line.Substring(0,eq).Trim():null;
        }
        private static Dictionary<string,string> ReadConfig(string path)
        {
            Dictionary<string,string> result=new Dictionary<string,string>(StringComparer.Ordinal);
            foreach(string line in ConfigLines(path)) { string key=ConfigKey(line); if(key!=null) result[key]=line.Substring(line.IndexOf('=')+1); }
            return result;
        }
        private void Change(Setting f,string value) { if(f.Value!=value) { f.Value=value; dirty=true; settingsMessage="Unsaved changes"; } }
        private void SaveSettings()
        {
            string tmp=null;
            try
            {
                Dictionary<string,string> changes=new Dictionary<string,string>(StringComparer.Ordinal);
                foreach(Setting f in settings) { string v; if(!Normalize(f,f.Value,out v)) throw new FormatException("Invalid value: "+f.Label); changes.Add(f.Key,v); }
                List<string> output=new List<string>(); Dictionary<string,bool> written=new Dictionary<string,bool>(StringComparer.Ordinal);
                foreach(string line in ConfigLines(editingFile))
                {
                    string key=ConfigKey(line),v;
                    if(key!=null && changes.TryGetValue(key,out v)) { if(!written.ContainsKey(key)) { output.Add(key+"="+v); written.Add(key,true); } }
                    else output.Add(line);
                }
                foreach(Setting f in settings) if(!written.ContainsKey(f.Key)) output.Add(f.Key+"="+changes[f.Key]);
                Directory.CreateDirectory(configPath);
                tmp=editingFile+"."+Guid.NewGuid().ToString("N")+".tmp";
                File.WriteAllLines(tmp,output.ToArray(),new UTF8Encoding(false));
                if(File.Exists(editingFile)) File.Replace(tmp,editingFile,null); else File.Move(tmp,editingFile);
                foreach(Setting f in settings) f.Value=changes[f.Key];
                dirty=false; capturing=null; expanded=null; settingsMessage="Saved. Live-aware mods update now; others need restart.";
                if (LoaderVersion == "0.3.0") EyesModAPI.API.NotifyConfigChanged(IOPath.GetFileNameWithoutExtension(editingFile));
                Debug.Log("[EyesModManager] Saved settings: "+editingFile);
            }
            catch(Exception ex) { settingsMessage="Save failed: "+ex.Message; Debug.LogError("[EyesModManager] Settings save: "+ex); }
            finally { if(tmp!=null) try { if(File.Exists(tmp)) File.Delete(tmp); } catch(Exception) {} }
        }
        private void DrawSettings(float x,float y,float w,float h,Color cream,Color gray,Color green,Color amber)
        {
            if(capturing!=null && Event.current.type==EventType.KeyDown)
            {
                captureFrame=Time.frameCount;
                KeyCode k=Event.current.keyCode;
                if(k==KeyCode.Escape) { capturing=null; settingsMessage=dirty?"Unsaved changes":"Key capture cancelled."; }
                else if(k!=KeyCode.None && k!=KeyCode.F6) { Change(capturing,k.ToString()); capturing=null; }
                Event.current.Use();
            }
            GameText(new Rect(x+20,y+12,w-40,60),"settings",48f,cream,true);
            GameText(new Rect(x+24,y+75,w-48,34),Short(editing.Title,60),30f,cream,false);
            Text(new Rect(x+24,y+112,w-48,22),"Config / "+IOPath.GetFileName(editingFile)+"  |  Live-aware mods update on save",small,gray);
            Fill(new Rect(x+24,y+139,w-48,1),gray);
            float listY=y+149,listH=h-245,inner=w-48,vw=inner-20;
            float total=0;
            Setting openChoice=expanded;
            foreach(Setting f in settings) total+=88+(openChoice==f?f.Choices.Length*30:0);
            settingsScroll=GUI.BeginScrollView(new Rect(x+24,listY,inner,listH),settingsScroll,new Rect(0,0,vw,Mathf.Max(listH-4,total)),false,false);
            try
            {
                float ry=0;
                foreach(Setting f in settings)
                {
                    float rh=88+(openChoice==f?f.Choices.Length*30:0);
                    Fill(new Rect(0,ry,vw,rh-6),new Color(.08f,.075f,.075f,.73f));
                    Text(new Rect(12,ry+5,vw-24,24),f.Label,normal,cream);
                    float cx=12,cw=vw-24;
                    Rect control=new Rect(cx,ry+31,cw,29);
                    if(f.Type=="bool") { bool b=f.Value=="True"; if(GameButton(new Rect(cx,ry+31,115,29),b?"on":"off",true)) Change(f,(!b).ToString()); }
                    else if(f.Type=="int" || f.Type=="float")
                    {
                        float n; if(!Number(f.Value,out n)) Number(f.Default,out n);
                        float next=GUI.HorizontalSlider(new Rect(cx,ry+38,cw-115,20),Mathf.Clamp(n,f.Min,f.Max),f.Min,f.Max);
                        if(next!=Mathf.Clamp(n,f.Min,f.Max)) { float snapped=Mathf.Clamp(f.Min+Mathf.Round((next-f.Min)/f.Step)*f.Step,f.Min,f.Max); if(next>=f.Max) snapped=f.Max; Change(f,f.Type=="int"?((int)snapped).ToString(Inv):snapped.ToString("R",Inv)); }
                        string typed=GUI.TextField(new Rect(cx+cw-100,ry+31,100,29),f.Value,32); Change(f,typed);
                    }
                    else if(f.Type=="text") Change(f,GUI.TextField(control,f.Value,256));
                    else if(f.Type=="key") { if(GameButton(control,capturing==f?"press key...":f.Value,true)) { capturing=f; expanded=null; settingsMessage="Press a key; Esc cancels. F6 is reserved."; } }
                    else if(f.Type=="choice")
                    {
                        if(GameButton(control,Short(f.Value,45)+"  v",true)) { expanded=expanded==f?null:f; capturing=null; }
                        // Draw options only when the row was expanded at the start of this GUI pass.
                        if(rh>88)
                        {
                            for(int i=0;i<f.Choices.Length;i++) if(GameButton(new Rect(cx+10,ry+84+i*30,cw-20,27),Short(f.Choices[i],55),true)) { Change(f,f.Choices[i]); expanded=null; }
                        }
                    }
                    Text(new Rect(12,ry+61,vw-24,20),Short(f.Help.Length>0?f.Help:"Default: "+f.Default,Math.Max(12,(int)((vw-24)/7))),small,gray);
                    ry+=rh;
                }
            }
            finally { GUI.EndScrollView(); }
            Text(new Rect(x+24,y+h-89,w-48,24),Short(settingsMessage,Math.Max(12,(int)((w-48)/7))),small,dirty?amber:gray);
            float bw=Mathf.Min(130f,(w-70)/3f);
            if(GameButton(new Rect(x+24,y+h-55,bw,38),"defaults",true)) { foreach(Setting f in settings) Change(f,f.Default); capturing=null; expanded=null; }
            if(GameButton(new Rect(x+(w-bw)*.5f,y+h-55,bw,38),"save",true)) SaveSettings();
            if(GameButton(new Rect(x+w-24-bw,y+h-55,bw,38),dirty?"discard":"back",true)) LeaveSettings();
        }
        private void DrawDetails(float x,float y,float w,float h,Color cream,Color gray)
        {
            GameText(new Rect(x+20,y+12,w-40,60),"details",48f,cream,true);
            string content=details.Title+"\nFile: "+details.Name+"\nVersion: "+details.Version+" | Author: "+details.Author+"\n\n"+details.Description+"\n\nStatus: "+details.Status+"\nDependencies: "+(details.Depends.Length==0?"None":details.Depends)+"\nMinimum API: "+(details.Api.Length==0?"None":details.Api)+"\nLibraries: "+(details.Libraries.Length==0?"None":details.Libraries)+"\nLoad order: "+details.Order+"\n\nFull exception details: Logs/ModLoader.log";
            float inner=w-70; float ch=Mathf.Max(h-160,description.CalcHeight(new GUIContent(content),inner)+25);
            detailScroll=GUI.BeginScrollView(new Rect(x+24,y+85,w-48,h-155),detailScroll,new Rect(0,0,inner,ch),false,false);
            try { Text(new Rect(0,0,inner,ch),content,description,cream); } finally { GUI.EndScrollView(); }
            if(GameButton(new Rect(x+w-154,y+h-55,130,38),"back",true)) details=null;
        }
        public void OnGUI()
        {
            if (!IsMenu) return;
            PrepareStyles();
            int oldDepth=GUI.depth; Color oldColor=GUI.color, oldContent=GUI.contentColor; bool oldEnabled=GUI.enabled;
            try
            {
                GUI.depth=-1000; GUI.color=Color.white; GUI.contentColor=Color.white; GUI.enabled=true;
                if (!visible) { if (nativeButton==null) Text(new Rect(22,Screen.height-42,150,25),"F6  |  Mods",normal,Color.white); return; }
                float w=Mathf.Min(Screen.width-32f,Mathf.Max(720f,Screen.width*.62f));
                float h=Mathf.Min(Screen.height-32f,Mathf.Max(500f,Screen.height*.72f));
                if(w<420f || h<320f) return;
                float x=(Screen.width-w)*.5f,y=(Screen.height-h)*.5f;
                Color cream=new Color(.90f,.88f,.84f,1f), gray=new Color(.72f,.70f,.67f,1f), green=new Color(.64f,.82f,.62f,1f), amber=new Color(1f,.72f,.40f,1f), red=new Color(.94f,.38f,.37f,1f);
                Fill(new Rect(0,0,Screen.width,Screen.height),new Color(0,0,0,.52f));
                Rect panel=new Rect(x,y,w,h);
                Fill(panel,new Color(.15f,.14f,.14f,.94f)); Frame(panel,cream,2f);
                if (editing != null) { DrawSettings(x,y,w,h,cream,gray,green,amber); return; }
                if (details != null) { DrawDetails(x,y,w,h,cream,gray); return; }
                GameText(new Rect(x+20,y+12,w-40,62),"mods",52f,cream,true);
                Text(new Rect(x+24,y+76,w-48,24),"Manager 0.5.0  by Kibokit   |   Loader " + LoaderVersion + "   |   " + rows.Count + " mods",small,gray);
                Text(new Rect(x+24,y+101,w-48,25),SupportsManagement?(SafeMode?"SAFE MODE - third-party mods skipped.":"Changes to enabled mods apply after restart."):"Install loader 0.3.0 to enable / disable mods.",normal,SupportsManagement?gray:amber);
                Fill(new Rect(x+24,y+132,w-48,1),new Color(.42f,.38f,.36f,1));
                float listY=y+144,listH=h-236,inner=w-48,viewW=inner-20;
                float textW=viewW-148, totalHeight=0;
                float[] rowHeights=new float[rows.Count];
                for(int i=0;i<rows.Count;i++)
                {
                    float dh=description.CalcHeight(new GUIContent(rows[i].Description),textW);
                    rowHeights[i]=Mathf.Max(156f,dh+90f); totalHeight+=rowHeights[i];
                }
                scroll=GUI.BeginScrollView(new Rect(x+24,listY,inner,listH),scroll,new Rect(0,0,viewW,Mathf.Max(listH-4,totalHeight)),false,false);
                try
                {
                    float ry=0;
                    for(int i=0;i<rows.Count;i++)
                    {
                        ModRow r=rows[i]; float rowH=rowHeights[i];
                        Fill(new Rect(0,ry,viewW,rowH-8),new Color(.08f,.075f,.075f,.73f));
                        Fill(new Rect(0,ry,3,rowH-8),r.Status=="Loaded"?green:(r.Status.StartsWith("Error")?red:gray));
                        GameText(new Rect(12,ry+5,textW,31),Short(r.Title,Math.Max(12,(int)(textW/11))),25f,cream,false);
                        Text(new Rect(12,ry+37,textW,20),Short("v"+r.Version+"  |  by "+r.Author,Math.Max(20,(int)(textW/7))),small,gray);
                        Text(new Rect(12,ry+58,textW,rowH-90),r.Description,description,cream);
                        Color status=r.Status=="Loaded"?green:(r.Status.StartsWith("Error")?red:gray);
                        Text(new Rect(12,ry+rowH-31,textW,20),Short(r.Name+"  |  "+r.Status,Math.Max(20,(int)(textW/7))),small,status);
                        if(r.Protected) GameText(new Rect(viewW-127,ry+9,115,28),"core",23f,gray,true);
                        else
                        {
                            if(GameButton(new Rect(viewW-127,ry+8,115,32),r.Desired?"disable":"enable",SupportsManagement)) Toggle(r);
                            Text(new Rect(viewW-125,ry+42,115,21),r.Desired?"Next: ON":"Next: OFF",small,r.Desired?green:amber);
                        }
                        if(r.SchemaPath != null && GameButton(new Rect(viewW-127,ry+70,115,32),"settings",true)) OpenSettings(r);
                        if(GameButton(new Rect(viewW-127,ry+106,115,32),"details",true)) { details=r; detailScroll=Vector2.zero; }
                        ry+=rowH;
                    }
                }
                finally { GUI.EndScrollView(); }
                if(rows.Count==0) Text(new Rect(x+28,listY+12,w-56,25),"No DLL files found.",normal,gray);
                Text(new Rect(x+24,y+h-88,w-48,24),Short(message,Math.Max(20,(int)((w-48)/7))),small,amber);
                if(GameButton(new Rect(x+24,y+h-55,130,38),"refresh",true)) { message=""; Refresh(); }
                Text(new Rect(x+166,y+h-51,w-332,30),"F6 / Esc  |  Logs/ModLoader.log",small,gray);
                if(GameButton(new Rect(x+w-154,y+h-55,130,38),"back",true)) Close();
            }
            finally { GUI.depth=oldDepth; GUI.color=oldColor; GUI.contentColor=oldContent; GUI.enabled=oldEnabled; }
        }
    }
}
