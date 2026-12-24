using HarmonyLib;
using System.Reflection;
using UnityEngine;
using Strings = Il2CppSystem.Collections.Generic.List<string>;

namespace PriconneBossDescFixup;

public sealed partial class Plugin
{
    static void AddCaptureHooks(List<Hook> hooks,Type dialog)
    {
        var enemy = Game("Elements.Data.MasterEnemyParameter+EnemyParameter");
        var skill = Game("Elements.PartsDialogMonsterDetail+BossSkillDescription");
        var skills = typeof(Il2CppSystem.Collections.Generic.List<>).MakeGenericType(skill);
        Require(skill,"DispOrder","Lines");
        Require(skills,"Count","Item");
        void Source(string name,Type result,params Type[] parameters)
        {
            var method = AccessTools.DeclaredMethod(dialog,name,parameters);
            if (method == null || method.IsStatic || method.ReturnType != result ||
                !method.GetParameters().Select(p=>p.ParameterType).SequenceEqual(parameters))
                throw new MissingMethodException(dialog.FullName,name);
            hooks.Add(new(method,"",Type.EmptyTypes,nameof(EnterSource),
                result == typeof(Strings) ? nameof(SourceResult) :
                name == "addBossSkillDescription" ? nameof(Appended) : null,nameof(LeaveSource)));
        }
        // Block unsupported nested paths even if they eventually call the ordinary builder.
        Source("InitializeGuest",typeof(void),Game("Elements.ParamDialogCommonAbstract"));
        foreach (var name in new[]{"InitializeRoboLlama","initializeRageLegion","initializeTrialBattle",
            "initializeStoryRaidEvent","initializeMiroku","initializeArachneBattle","initializeEmpress"})
            Source(name,typeof(void),Game("Elements.ParamDialogMonsterDetail"));
        Source("createDetailStringList",typeof(Strings),Game("Elements.Data.MasterUnitEnemyData+UnitEnemyData"),enemy);
        Source("commentToLineStringList",typeof(Strings),typeof(string));
        Source("createBossSkillDescription",typeof(Strings),typeof(int),typeof(int));
        Source("addBossSkillDescription",typeof(void),skills,typeof(int),typeof(string));
        Source("createShadowSkillDescription",typeof(Strings),enemy,typeof(int));
        Source("noColorStringToLineStringList",typeof(Strings),typeof(string),typeof(bool));
        Source("colorStringToLineStringList",typeof(Strings),typeof(string));
    }

    sealed record Chunk(Entry Entry,string[] Rows);
    sealed class Capture
    {
        public readonly List<Chunk> Parts = new();
        public readonly List<string> Expected = new();
        public Strings? Rows;
        public Component? Controller;
        public bool Complete,Invalid;
    }

    sealed class SourceCall
    {
        public readonly SourceCall? Parent;
        public readonly Component Dialog;
        public readonly string Name;
        public readonly object[] Args;
        public Capture? Data;
        public readonly List<string> Lines = new();
        public readonly List<string> Wrapped = new();
        public readonly List<Chunk> Skills = new();
        public int Count;
        public SourceCall(SourceCall? parent,Component dialog,string name,object[] args)
            => (Parent,Dialog,Name,Args) = (parent,dialog,name,args);
    }

    [ThreadStatic] static SourceCall? source;
    static bool Eligible(SourceCall call) => call.Name is "InitializeParam" or "initializeTrialBattle";

    static void EnterSource(Component __instance,MethodBase __originalMethod,object[] __args,out SourceCall __state)
    {
        var call = new SourceCall(source,__instance,__originalMethod.Name,__args);
        source = __state = call;
        if (active == null) return;
        Run(p=>{
            var parent = call.Parent;
            if (call.Name == "InitializeParam")
            {
                for (var ancestor=parent;ancestor!=null;ancestor=ancestor.Parent)
                    if (!Eligible(ancestor) && ancestor.Dialog == call.Dialog) return;
                call.Data = new Capture();
                return;
            }
            if (parent?.Data is not { } data || parent.Dialog != call.Dialog) return;
            if (call.Name == "initializeTrialBattle" && parent.Name == "InitializeParam")
                call.Data = data;
            if (call.Name == "createDetailStringList" && Eligible(parent))
            {
                call.Data = data;
                if (data.Rows != null) { data.Invalid = true; return; }
                data.Invalid = true;
                data.Controller = Get<Component>(call.Dialog,"monsterDetailTextController");
                data.Invalid = false;
                return;
            }
            if (parent.Name == "createDetailStringList" && call.Name is
                "commentToLineStringList" or "createBossSkillDescription" or "createShadowSkillDescription")
                call.Data = data;
            if (call.Name == "addBossSkillDescription" && parent.Name == "createBossSkillDescription")
            {
                call.Data = data;
                CapturePart(call,_=>call.Count = Get<int>(call.Args[0],"Count"));
            }
            // Only the outer wrapper at this exact depth owns a raw input.
            if (call.Name is "noColorStringToLineStringList" or "colorStringToLineStringList" &&
                parent.Name is "addBossSkillDescription" or "createShadowSkillDescription")
                call.Data = data;
        });
    }

    static void LeaveSource(SourceCall? __state,Exception? __exception)
    {
        if (__state == null) return;
        source = __state.Parent;
        if (__exception != null && __state.Data is { } data) data.Invalid = true;
    }

    static string[] Snapshot(Strings list)
    {
        var rows = new string[list.Count];
        for (int i=0;i<rows.Length;i++) rows[i] = list[i] ?? throw new InvalidOperationException("Null native row");
        return rows;
    }

    static void CapturePart(SourceCall call,Action<Capture> collect)
    {
        if (call.Data is not { Invalid:false } data) return;
        try { collect(data); }
        catch (Exception ex)
        {
            data.Invalid = true;
            active?.Log.LogWarning("Native fallback at "+call.Name+": "+ex.GetBaseException().Message);
        }
    }

    static void Appended(SourceCall __state) => CapturePart(__state,data=>{
        var list = __state.Args[0];
        int count = Get<int>(list,"Count");
        if (count == __state.Count && __state.Lines.Count == 0) return;
        if (count != __state.Count+1 || __state.Lines.Count == 0)
            throw new InvalidOperationException("Ambiguous skill append");
        var item = At(list,__state.Count);
        var rows = Snapshot(Get<Strings>(item,"Lines"));
        if (!rows.Where(s=>s.Length != 0).SequenceEqual(__state.Wrapped.Where(s=>s.Length != 0)))
            throw new InvalidOperationException("Incomplete wrapper coverage");
        var entry = new Entry(SourceKind.BossSkill,string.Join("\n",__state.Lines),
            (int)__state.Args[1],Get<int>(item,"DispOrder"));
        if (entry.Text.Length == 0 || !rows.Any(s=>s.Length != 0))
            throw new InvalidOperationException("Empty appended skill");
        __state.Parent!.Skills.Add(new Chunk(entry,rows));
    });

    static void SourceResult(SourceCall __state,Strings __result) => CapturePart(__state,data=>{
        var call = __state;
        var rows = Snapshot(__result);
        switch (call.Name)
        {
            case "commentToLineStringList":
                if (data.Rows != null || data.Parts.Count != 0 || call.Args[0] is not string { Length:>0 } text)
                    throw new InvalidOperationException("Missing or duplicate comment");
                data.Rows = __result;
                data.Parts.Add(new(new(SourceKind.Comment,text,0),rows));
                data.Expected.AddRange(rows);
                break;
            case "noColorStringToLineStringList":
            case "colorStringToLineStringList":
                var parent = call.Parent!;
                string raw = (string)call.Args[0];
                if (parent.Name == "addBossSkillDescription")
                {
                    parent.Lines.Add(raw);
                    parent.Wrapped.AddRange(rows);
                }
                else
                {
                    if (call.Name != "noColorStringToLineStringList" || call.Args[1] is not true ||
                        raw.Length < 2 || raw[0] != '・')
                        throw new InvalidOperationException("Unverified Shadow decoration");
                    parent.Skills.Add(new(new(SourceKind.ShadowSkill,raw[1..],(int)parent.Args[1],
                        HasSyntheticBullet:true),rows));
                }
                break;
            case "createBossSkillDescription":
            case "createShadowSkillDescription":
                // Native emission decides ties. Never sort the actual source strings or join wrapped rows.
                var emitted = rows.Where(s=>s.Length != 0).ToArray();
                int offset = 0;
                while (call.Skills.Count > 0)
                {
                    var matches = call.Skills.Where(part=>{
                        var body = part.Rows.Where(s=>s.Length != 0).ToArray();
                        return body.Length > 0 && emitted.Skip(offset).Take(body.Length).SequenceEqual(body);
                    }).OrderBy(part=>part.Entry.DispOrder).ToArray();
                    if (matches.Length == 0 || matches.Any(m=>m.Entry.Text != matches[0].Entry.Text))
                        throw new InvalidOperationException("Unmatched or ambiguous skill order");
                    var next = matches[0];
                    data.Parts.Add(next);
                    offset += next.Rows.Count(s=>s.Length != 0);
                    call.Skills.Remove(next);
                }
                if (offset != emitted.Length) throw new InvalidOperationException("Uncaptured skill rows");
                data.Expected.AddRange(rows);
                break;
            case "createDetailStringList":
                if (data.Rows?.Pointer != __result.Pointer || !data.Expected.Where(s=>s.Length != 0).SequenceEqual(rows.Where(s=>s.Length != 0)))
                    throw new InvalidOperationException("Detail list provenance mismatch");
                data.Expected.Clear();
                data.Expected.AddRange(rows);
                data.Complete = true;
                break;
        }
    });
}
