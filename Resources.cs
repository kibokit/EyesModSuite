using System;
using System.Collections;
using System.IO;
using UnityEngine;
using IOPath=System.IO.Path;
namespace EyesModAPI
{
    public delegate void AudioLoaded(AudioClip clip,string error);
    public static class ModAssets
    {
        public static string GetPath(string modId,string relative)
        {
            if(string.IsNullOrEmpty(modId)||string.IsNullOrEmpty(relative)||IOPath.IsPathRooted(relative)) throw new ArgumentException("Invalid asset path");
            foreach(char c in modId) if(!((c>='a'&&c<='z')||(c>='A'&&c<='Z')||(c>='0'&&c<='9')||c=='-'||c=='_')) throw new ArgumentException("Invalid mod ID");
            string root=IOPath.GetFullPath(IOPath.Combine(IOPath.Combine(IOPath.Combine(IOPath.GetDirectoryName(Application.dataPath),"Mods"),"Assets"),modId));
            string full=IOPath.GetFullPath(IOPath.Combine(root,relative));
            if(!full.StartsWith(root+IOPath.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase)) throw new ArgumentException("Asset path escapes mod directory");
            return full;
        }
        public static byte[] ReadBytes(string modId,string relative) { return File.ReadAllBytes(GetPath(modId,relative)); }
        public static Texture2D LoadTexture(string modId,string relative)
        {
            byte[] data=ReadBytes(modId,relative); Texture2D t=new Texture2D(2,2);
            try { if(!t.LoadImage(data)) throw new IOException("Texture could not be decoded"); return t; } catch { UnityEngine.Object.Destroy(t); throw; }
        }
        public static AssetBundle LoadBundle(string modId,string relative) { return AssetBundle.CreateFromFile(GetPath(modId,relative)); }
        public static AssetBundleCreateRequest LoadBundleAsync(string modId,string relative) { return AssetBundle.CreateFromMemory(ReadBytes(modId,relative)); }
        public static IEnumerator LoadAudio(string modId,string relative,bool threeD,AudioLoaded completed)
        {
            if(completed==null) throw new ArgumentNullException("completed");
            string path=GetPath(modId,relative); WWW request=new WWW(new Uri(path).AbsoluteUri);
            try { yield return request; if(!string.IsNullOrEmpty(request.error)) completed(null,request.error); else { AudioClip clip=request.GetAudioClip(threeD,false); completed(clip,clip==null?"Audio decode failed":null); } }
            finally { request.Dispose(); }
        }
    }
}
