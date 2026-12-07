using System;
using System.IO;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;
using System.Collections.Generic;
// Desktop-only tool. No Unity or game assemblies are executed.
internal static class Patcher
{
    static MethodDefinition Find(ModuleDefinition m,string type,string method,int count)
    {
        return m.Types.Single(t=>t.FullName==type).Methods.Single(x=>x.Name==method&&x.Parameters.Count==count);
    }
    static void Main(string[] a)
    {
        if(a.Length!=4) throw new ArgumentException("Patcher <runtime> <game assembly> <firstpass> <output dir>");
        using(var rt=AssemblyDefinition.ReadAssembly(a[0]))
        using(var game=AssemblyDefinition.ReadAssembly(a[1]))
        using(var first=AssemblyDefinition.ReadAssembly(a[2]))
        {
            var r=rt.MainModule; var g=game.MainModule; var f=first.MainModule;
            var awake=Find(g,"MenuScene","Awake",0);
            var show=awake.Body.Instructions.Select(i=>i.Operand as MethodReference).FirstOrDefault(m=>m!=null&&m.DeclaringType.FullName=="UnityEngine.Screen"&&m.Name=="set_showCursor");
            var unlock=awake.Body.Instructions.Select(i=>i.Operand as MethodReference).FirstOrDefault(m=>m!=null&&m.DeclaringType.FullName=="UnityEngine.Screen"&&m.Name=="set_lockCursor");
            if(show==null||unlock==null) throw new InvalidOperationException("Unsupported MenuScene.Awake body");
            // Replaces the original/legacy bootstrap, not the rest of the assembly.
            awake.Body=new MethodBody(awake); var p=awake.Body.GetILProcessor();
            p.Emit(OpCodes.Ldc_I4_1); p.Emit(OpCodes.Call,show); p.Emit(OpCodes.Ldc_I4_0); p.Emit(OpCodes.Call,unlock); p.Emit(OpCodes.Call,g.ImportReference(Find(r,"EyesLoader.Loader","Start",0))); p.Emit(OpCodes.Ret);
            AddHook(g,r,"TakeIt","clicked",0); AddHook(g,r,"Eye","clicked",0);
            AddHook(g,r,"Environment","changeCameraToGirl",0); AddHook(g,r,"Environment","changeCameraToPlayer",0);
            AddHook(g,r,"FootSteps","SetSpeed",0); AddHook(g,r,"Girl","cameraFoV",1);
            AddHook(f,r,"AIPath","whichFloor",1);
            Directory.CreateDirectory(a[3]); game.Write(Path.Combine(a[3],Path.GetFileName(a[1]))); first.Write(Path.Combine(a[3],Path.GetFileName(a[2])));
            // Verify that the output is readable and the entrypoint exists.
            using(var check=AssemblyDefinition.ReadAssembly(Path.Combine(a[3],Path.GetFileName(a[1])))) { Find(check.MainModule,"MenuScene","Awake",0); }
            Console.WriteLine("Patched menu and seven hook targets.");
        }
    }
    static void Widen(Instruction i)
    {
        switch(i.OpCode.Code) {
            case Code.Br_S:i.OpCode=OpCodes.Br;break; case Code.Brfalse_S:i.OpCode=OpCodes.Brfalse;break; case Code.Brtrue_S:i.OpCode=OpCodes.Brtrue;break;
            case Code.Beq_S:i.OpCode=OpCodes.Beq;break;case Code.Bge_S:i.OpCode=OpCodes.Bge;break;case Code.Bgt_S:i.OpCode=OpCodes.Bgt;break;case Code.Ble_S:i.OpCode=OpCodes.Ble;break;case Code.Blt_S:i.OpCode=OpCodes.Blt;break;
            case Code.Bne_Un_S:i.OpCode=OpCodes.Bne_Un;break;case Code.Bge_Un_S:i.OpCode=OpCodes.Bge_Un;break;case Code.Bgt_Un_S:i.OpCode=OpCodes.Bgt_Un;break;case Code.Ble_Un_S:i.OpCode=OpCodes.Ble_Un;break;case Code.Blt_Un_S:i.OpCode=OpCodes.Blt_Un;break;case Code.Leave_S:i.OpCode=OpCodes.Leave;break;
        }
    }
    static void AddHook(ModuleDefinition m,ModuleDefinition r,string type,string method,int count)
    {
        var md=Find(m,type,method,count); var b=md.Body; var il=b.GetILProcessor();
        if(b.Instructions.Any(i=>{var mr=i.Operand as MethodReference;return mr!=null&&mr.DeclaringType.FullName=="EyesLoader.Hooks"&&mr.Name=="Before";})) { Console.WriteLine("Already hooked: "+type+"."+method); return; }
        if(!md.HasThis||b.HasExceptionHandlers||md.Parameters.Any(x=>!x.ParameterType.IsValueType||x.ParameterType.IsByReference)|| (md.ReturnType.MetadataType!=MetadataType.Void&&!md.ReturnType.IsValueType)) throw new InvalidOperationException("Unsupported hook signature: "+md.FullName);
        var hasHooks=m.ImportReference(Find(r,"EyesLoader.Hooks","HasHooks",1)); var before=m.ImportReference(Find(r,"EyesLoader.Hooks","Before",4)); var after=m.ImportReference(Find(r,"EyesLoader.Hooks","After",2));
        var arg=m.ImportReference(Find(r,"EyesLoader.HookCall","GetArgument",1)); var result=m.ImportReference(Find(r,"EyesLoader.HookCall","GetResult",0));
        var cancel=m.ImportReference(r.Types.Single(t=>t.FullName=="EyesLoader.HookCall").Fields.Single(x=>x.Name=="Cancel"));
        var call=new VariableDefinition(m.ImportReference(r.Types.Single(t=>t.FullName=="EyesLoader.HookCall"))); b.Variables.Add(call); b.InitLocals=true;
        bool returns=md.ReturnType.MetadataType!=MetadataType.Void; VariableDefinition value=null;
        if(returns) { value=new VariableDefinition(md.ReturnType); b.Variables.Add(value); }
        var original=b.Instructions.ToArray(); foreach(var i in original) Widen(i);
        var first=original[0]; var skip=il.Create(OpCodes.Ldloc,call);
        var prefix=new List<Instruction>();
        prefix.Add(il.Create(OpCodes.Ldstr,type+"."+method)); prefix.Add(il.Create(OpCodes.Call,hasHooks)); prefix.Add(il.Create(OpCodes.Brfalse,first));
        prefix.Add(il.Create(OpCodes.Ldstr,type+"."+method)); prefix.Add(il.Create(OpCodes.Ldarg_0)); prefix.Add(il.Create(OpCodes.Ldc_I4,count)); prefix.Add(il.Create(OpCodes.Newarr,m.TypeSystem.Object));
        for(int i=0;i<count;i++) { var param=md.Parameters[i]; prefix.Add(il.Create(OpCodes.Dup)); prefix.Add(il.Create(OpCodes.Ldc_I4,i)); prefix.Add(il.Create(OpCodes.Ldarg,param)); prefix.Add(il.Create(OpCodes.Box,param.ParameterType)); prefix.Add(il.Create(OpCodes.Stelem_Ref)); }
        if(returns) { prefix.Add(il.Create(OpCodes.Ldloc,value)); prefix.Add(il.Create(OpCodes.Box,md.ReturnType)); } else prefix.Add(il.Create(OpCodes.Ldnull));
        prefix.Add(il.Create(OpCodes.Call,before)); prefix.Add(il.Create(OpCodes.Stloc,call)); prefix.Add(il.Create(OpCodes.Ldloc,call)); prefix.Add(il.Create(OpCodes.Ldfld,cancel)); prefix.Add(il.Create(OpCodes.Brtrue,skip));
        for(int i=0;i<count;i++) { var param=md.Parameters[i]; prefix.Add(il.Create(OpCodes.Ldloc,call)); prefix.Add(il.Create(OpCodes.Ldc_I4,i)); prefix.Add(il.Create(OpCodes.Callvirt,arg)); prefix.Add(il.Create(OpCodes.Unbox_Any,param.ParameterType)); prefix.Add(il.Create(OpCodes.Starg,param)); }
        foreach(var i in prefix) il.InsertBefore(first,i);
        foreach(var ret in original.Where(i=>i.OpCode==OpCodes.Ret))
        {
            // Preserve branch targets by reusing the original ret instruction.
            if(returns) { ret.OpCode=OpCodes.Stloc; ret.Operand=value; }
            else { ret.OpCode=OpCodes.Ldloc; ret.Operand=call; }
            var seq=new List<Instruction>();
            if(returns) { seq.Add(il.Create(OpCodes.Ldloc,call)); seq.Add(il.Create(OpCodes.Ldloc,value)); seq.Add(il.Create(OpCodes.Box,md.ReturnType)); }
            else seq.Add(il.Create(OpCodes.Ldnull));
            seq.Add(il.Create(OpCodes.Call,after)); seq.Add(returns?il.Create(OpCodes.Unbox_Any,md.ReturnType):il.Create(OpCodes.Pop)); seq.Add(il.Create(OpCodes.Ret));
            Instruction cursor=ret; foreach(var i in seq) { il.InsertAfter(cursor,i); cursor=i; }
        }
        il.Append(skip);
        if(returns) { il.Emit(OpCodes.Ldloc,call); il.Emit(OpCodes.Callvirt,result); } else il.Emit(OpCodes.Ldnull);
        il.Emit(OpCodes.Call,after); if(returns) il.Emit(OpCodes.Unbox_Any,md.ReturnType); else il.Emit(OpCodes.Pop); il.Emit(OpCodes.Ret);
        Console.WriteLine("Hook: "+type+"."+method);
    }
}
