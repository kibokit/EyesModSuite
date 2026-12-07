using System;
using System.IO;
using System.Reflection;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using IOPath = System.IO.Path;
[assembly: AssemblyVersion("0.3.0.0")]
[assembly: AssemblyTitle("Eyes Mod Loader Runtime")]
[assembly: AssemblyCompany("Kibokit")]
namespace EyesLoader
{
    public static class Log
    {
        private static readonly object Gate = new object();
        internal static string FilePath;
        public static void Info(string source,string message) { Write("INFO",source,message); }
        public static void Warn(string source,string message) { Write("WARN",source,message); }
        public static void Error(string source,string message) { Write("ERROR",source,message); }
        private static void Write(string level,string source,string message)
        {
            string line=DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff",CultureInfo.InvariantCulture)+" ["+level+"] ["+source+"] "+message;
            lock(Gate) { try { if(FilePath!=null) File.AppendAllText(FilePath,line+System.Environment.NewLine); } catch(Exception) {} }
            if(level=="ERROR") Debug.LogError(line); else if(level=="WARN") Debug.LogWarning(line); else Debug.Log(line);
        }
    }
    public static class Loader
    {
        public const string Version="0.3.0", ApiVersion="0.2.0";
        private static readonly AppDomain Domain=AppDomain.CurrentDomain;
        private static string root, mods, disabled, libraries;
        private static bool safe;
        private static readonly Dictionary<string,Mod> entries=new Dictionary<string,Mod>(StringComparer.OrdinalIgnoreCase);
        private sealed class Mod
        {
            public string Name,Path,Version="0.0.0",Api="",Depends="",Libraries="",Error;
            public int Order, State; public bool Core, Loaded;
        }
        public static void Start()
        {
            if(Domain.GetData("EyesModsLoaded")!=null) return;
            Domain.SetData("EyesModsLoaded",true);
            Domain.SetData("EyesModLoader.Version",Version);
            try
            {
                root=IOPath.GetDirectoryName(Application.dataPath); mods=IOPath.Combine(root,"Mods");
                string config=IOPath.Combine(root,"Config"); disabled=IOPath.Combine(config,"DisabledMods"); libraries=IOPath.Combine(mods,"Libraries");
                Directory.CreateDirectory(mods); Directory.CreateDirectory(disabled); Directory.CreateDirectory(libraries);
                string logs=IOPath.Combine(root,"Logs"); Directory.CreateDirectory(logs); Log.FilePath=IOPath.Combine(logs,"ModLoader.log");
                try { if(File.Exists(Log.FilePath)&&new FileInfo(Log.FilePath).Length>2097152) { string old=Log.FilePath+".old"; if(File.Exists(old)) File.Delete(old); File.Move(Log.FilePath,old); } } catch(Exception) {}
                safe=File.Exists(IOPath.Combine(config,"SafeMode.flag")) || Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
                Domain.SetData("EyesModLoader.SafeMode",safe); Log.Info("EyesModLoader","Version "+Version+" by Kibokit; safe mode="+safe);
                if(!safe) Domain.AssemblyResolve+=ResolveLibrary;
                string[] files=Directory.GetFiles(mods,"*.dll"); Array.Sort(files,StringComparer.OrdinalIgnoreCase);
                foreach(string file in files) { Mod m=Read(file); entries.Add(m.Name,m); }
                LoadCore("EyesModAPIBootstrap.dll"); LoadCore("EyesModManager.dll");
                List<Mod> ordered=new List<Mod>(entries.Values); ordered.Sort(delegate(Mod a,Mod b) { int c=a.Order.CompareTo(b.Order); return c==0?StringComparer.OrdinalIgnoreCase.Compare(a.Name,b.Name):c; });
                foreach(Mod m in ordered) Load(m);
                int loaded=0; foreach(Mod m in ordered) if(m.Loaded) loaded++;
                Log.Info("EyesModLoader","Loaded mods: "+loaded+" / "+ordered.Count);
            }
            catch(Exception e) { Log.Error("EyesModLoader",e.ToString()); }
        }
        private static Assembly ResolveLibrary(object sender,ResolveEventArgs args)
        {
            try { AssemblyName n=new AssemblyName(args.Name); string name=n.Name; if(!IsSimpleName(name)) return null; foreach(Assembly a in Domain.GetAssemblies()) if(a.FullName==args.Name) return a; string path=IOPath.Combine(libraries,name+".dll"); if(!File.Exists(path)) return null; AssemblyName candidate=AssemblyName.GetAssemblyName(path); if(!string.Equals(candidate.Name,name,StringComparison.OrdinalIgnoreCase) || (n.Version!=null && !n.Version.Equals(candidate.Version))) return null; return Assembly.LoadFrom(path); } catch(Exception e) { Log.Warn("Resolver",e.Message); return null; }
        }
        private static bool IsSimpleName(string s) { return !string.IsNullOrEmpty(s)&&s!="."&&s!=".."&&s.IndexOfAny(IOPath.GetInvalidFileNameChars())<0&&s.IndexOf('/')<0&&s.IndexOf('\\')<0; }
        private static Mod Read(string path)
        {
            Mod m=new Mod(); m.Path=path; m.Name=IOPath.GetFileName(path); m.Core=string.Equals(m.Name,"EyesModAPIBootstrap.dll",StringComparison.OrdinalIgnoreCase)||string.Equals(m.Name,"EyesModManager.dll",StringComparison.OrdinalIgnoreCase);
            try
            {
                m.Version=AssemblyName.GetAssemblyName(path).Version.ToString();
                string info=IOPath.ChangeExtension(path,".modinfo"); if(!File.Exists(info)) { Domain.SetData("EyesModLoader.Depends:"+m.Name.ToLowerInvariant(),""); return m; } if(new FileInfo(info).Length>32768) throw new IOException("Metadata too large");
                foreach(string raw in File.ReadAllLines(info)) { string line=raw.Trim(); if(line.StartsWith("#")||line.StartsWith(";")) continue; int i=line.IndexOf('='); if(i<1) continue; string k=line.Substring(0,i).Trim().ToLowerInvariant(),v=line.Substring(i+1).Trim(); if(k=="version") m.Version=v; else if(k=="api") m.Api=v; else if(k=="depends") m.Depends=v; else if(k=="libraries") m.Libraries=v; else if(k=="order") m.Order=int.Parse(v,CultureInfo.InvariantCulture); }
            } catch(Exception e) { m.Error=e.Message; }
            Domain.SetData("EyesModLoader.Depends:"+m.Name.ToLowerInvariant(),m.Depends);
            return m;
        }
        private static void LoadCore(string name) { Mod m; if(entries.TryGetValue(name,out m)) Load(m); else Log.Warn("EyesModLoader","Missing core: "+name); }
        private static void Finish(Mod m,string status,bool loaded) { m.State=2; m.Loaded=loaded; Domain.SetData("EyesModLoader.Status:"+m.Name.ToLowerInvariant(),status); if(loaded) Log.Info(m.Name,status); else Log.Warn(m.Name,status); }
        private static System.Version ParseVersion(string v)
        {
            string[] p=v.Trim().Split('.'); if(p.Length<1||p.Length>4) throw new FormatException("Invalid version: "+v); int[] n=new int[4]; for(int i=0;i<p.Length;i++) { n[i]=int.Parse(p[i],CultureInfo.InvariantCulture); if(n[i]<0) throw new FormatException("Invalid version: "+v); } return new System.Version(n[0],n[1],n[2],n[3]);
        }
        private static bool Load(Mod m)
        {
            if(m.State==2) return m.Loaded;
            if(m.State==1) { Finish(m,"Error: dependency cycle",false); return false; }
            m.State=1;
            try
            {
                if(!m.Core && safe) { Finish(m,"Safe mode",false); return false; }
                if(!m.Core && File.Exists(IOPath.Combine(disabled,m.Name+".disabled"))) { Finish(m,"Disabled",false); return false; }
                if(m.Error!=null) throw new InvalidOperationException(m.Error);
                if(!m.Core && m.Api.Length>0) { Mod api; if(ParseVersion(ApiVersion).CompareTo(ParseVersion(m.Api))<0 || !entries.TryGetValue("EyesModAPIBootstrap.dll",out api)||!api.Loaded) throw new InvalidOperationException("Requires API >= "+m.Api); }
                if(!m.Core) foreach(string raw in m.Depends.Split(','))
                {
                    string dep=raw.Trim(); if(dep.Length==0) continue; int i=dep.IndexOf(">=",StringComparison.Ordinal); string name=(i<0?dep:dep.Substring(0,i)).Trim(); if(!IsSimpleName(name)) throw new FormatException("Invalid dependency: "+name); if(!name.EndsWith(".dll",StringComparison.OrdinalIgnoreCase)) name+=".dll";
                    Mod other; if(!entries.TryGetValue(name,out other)) throw new InvalidOperationException("Missing dependency: "+name);
                    if(i>=0 && ParseVersion(other.Version).CompareTo(ParseVersion(dep.Substring(i+2)))<0) throw new InvalidOperationException("Dependency version too old: "+dep);
                    if(!Load(other)) throw new InvalidOperationException("Dependency failed: "+name);
                }
                if(!m.Core) foreach(string raw in m.Libraries.Split(',')) { string lib=raw.Trim(); if(lib.Length==0) continue; if(!IsSimpleName(lib)) throw new FormatException("Invalid library: "+lib); if(!lib.EndsWith(".dll",StringComparison.OrdinalIgnoreCase)) lib+=".dll"; if(!File.Exists(IOPath.Combine(libraries,lib))) throw new FileNotFoundException("Missing library: "+lib); }
                Assembly a=Assembly.LoadFrom(m.Path); Type t=a.GetType("EyesMod.EntryPoint"); if(t==null) throw new MissingMethodException("EyesMod.EntryPoint"); MethodInfo init=t.GetMethod("Initialize",BindingFlags.Public|BindingFlags.Static,null,Type.EmptyTypes,null); if(init==null) throw new MissingMethodException("Initialize()"); init.Invoke(null,null); Finish(m,"Loaded",true); return true;
            } catch(Exception e) { if(m.State!=2) Finish(m,"Error: "+e.GetBaseException().Message,false); Log.Error(m.Name,e.ToString()); return false; }
        }
    }
    public delegate void HookHandler(HookCall call);
    public sealed class HookCall
    {
        public readonly string Method; public readonly object Instance; public readonly object[] Arguments;
        public bool Cancel; public object Result;
        private readonly object[] originals; private readonly object defaultResult;
        internal HookCall(string method,object instance,object[] args,object result) { Method=method; Instance=instance; Arguments=args; originals=(object[])args.Clone(); Result=defaultResult=result; }
        public object GetArgument(int i) { object v=Arguments[i]; return v!=null&&v.GetType()==originals[i].GetType()?v:originals[i]; }
        public object GetResult() { return defaultResult!=null&&Result!=null&&Result.GetType()==defaultResult.GetType()?Result:defaultResult; }
    }
    public static class Hooks
    {
        private static readonly Dictionary<string,List<HookHandler>> Pre=new Dictionary<string,List<HookHandler>>(), Post=new Dictionary<string,List<HookHandler>>();
        public static readonly string[] Supported={"TakeIt.clicked","Eye.clicked","Environment.changeCameraToGirl","Environment.changeCameraToPlayer","FootSteps.SetSpeed","Girl.cameraFoV","AIPath.whichFloor"};
        public static void AddPrefix(string method,HookHandler handler) { Add(Pre,method,handler); }
        public static void AddPostfix(string method,HookHandler handler) { Add(Post,method,handler); }
        public static void RemovePrefix(string method,HookHandler handler) { Remove(Pre,method,handler); }
        public static void RemovePostfix(string method,HookHandler handler) { Remove(Post,method,handler); }
        private static void Add(Dictionary<string,List<HookHandler>> map,string method,HookHandler h) { if(Array.IndexOf(Supported,method)<0) throw new ArgumentException("Unsupported hook: "+method); if(h==null) throw new ArgumentNullException("handler"); List<HookHandler> l; if(!map.TryGetValue(method,out l)) { l=new List<HookHandler>(); map.Add(method,l); } if(!l.Contains(h)) l.Add(h); }
        private static void Remove(Dictionary<string,List<HookHandler>> map,string method,HookHandler h) { List<HookHandler> l; if(map.TryGetValue(method,out l)) l.Remove(h); }
        private static void Dispatch(Dictionary<string,List<HookHandler>> map,HookCall call) { List<HookHandler> l; if(!map.TryGetValue(call.Method,out l)) return; foreach(HookHandler h in l.ToArray()) try { h(call); } catch(Exception e) { Log.Error("Hooks",call.Method+": "+e); } }
        public static bool HasHooks(string method) { List<HookHandler> l; return (Pre.TryGetValue(method,out l)&&l.Count>0)||(Post.TryGetValue(method,out l)&&l.Count>0); }
        public static HookCall Before(string method,object instance,object[] args,object result) { HookCall c=new HookCall(method,instance,args,result); Dispatch(Pre,c); return c; }
        public static object After(HookCall call,object result) { if(call==null) return result; call.Result=result; Dispatch(Post,call); return result!=null&&call.Result!=null&&call.Result.GetType()==result.GetType()?call.Result:result; }
    }
}
