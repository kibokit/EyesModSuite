using System;
using UnityEngine;
using EyesModAPI;
using EyesLoader;
[assembly: System.Reflection.AssemblyVersion("1.0.0.0")]
[assembly: System.Reflection.AssemblyTitle("Eyes SDK Example")]
[assembly: System.Reflection.AssemblyCompany("Kibokit")]
namespace EyesMod
{
    public static class EntryPoint
    {
        private static bool verbose;
        private static float fovScale=1f;
        public static void Initialize()
        {
            LoadSettings();
            API.OnConfigChanged+=Changed;
            API.OnGameStarted+=Started;
            Hooks.AddPostfix("TakeIt.clicked",SackClick);
            Hooks.AddPrefix("Girl.cameraFoV",CameraPrefix);
            Log.Info("SDKExample","Initialized by Kibokit");
        }
        private static void LoadSettings()
        {
            ModConfig cfg=new ModConfig("SDKExample"); verbose=cfg.GetBool("Verbose",true); fovScale=cfg.GetFloat("FovScale",1f);
            if(float.IsNaN(fovScale)||float.IsInfinity(fovScale)||fovScale<0.5f||fovScale>1.5f) fovScale=1f;
        }
        private static void Changed(string id) { if(id=="SDKExample") { LoadSettings(); Log.Info("SDKExample","Settings reloaded live"); } }
        private static void Started(GameSnapshot state) { if(verbose) Log.Info("SDKExample","New game, target="+state.RequiredSacks); }
        private static void SackClick(HookCall call) { if(verbose) Log.Info("SDKExample","TakeIt.clicked postfix (cancelled="+call.Cancel+")"); }
        private static void CameraPrefix(HookCall call) { if(fovScale!=1f) call.Arguments[0]=(float)call.GetArgument(0)*fovScale; }
    }
}
