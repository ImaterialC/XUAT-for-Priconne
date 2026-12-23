using BepInEx;
using BepInEx.Unity.IL2CPP;
using HarmonyLib;
using System.Reflection;
using System.Security.Cryptography;
using UnityEngine;
using Strings = Il2CppSystem.Collections.Generic.List<string>;

namespace PriconneBossDescFixup;

// Original monster hooks and layout by Dakari. Standalone split and lookup by Cornelia.
[BepInPlugin("PriconneBossDescFixup","PriconneBossDescFixup","1.0.0")]
[BepInDependency("gravydevsupreme.xunity.autotranslator")]
[BepInDependency("PriconneTLFixup", BepInDependency.DependencyFlags.SoftDependency)]
public sealed partial class Plugin : BasePlugin
{
    enum Mode { Disabled, Observe, Standalone, TakeOverVerified }
    const string Owner = "com.github.kevga.priconnetlfixup";
    const string Digest = "81935febcf3682ac580504cbf95a96319a1420723c684f626115c1b3b53ff1c6";
    static Plugin? active;
    internal Bridge Translator = null!;
    Mode mode;
    bool trace;
    internal bool Passive => mode == Mode.Observe;
    internal void Trace(string s)
    {
        if (trace) Log.LogInfo($"frame={Time.frameCount} {s}");
    }
    internal static void Run(Action<Plugin> call)
    {
        if (active is not { } p) return;
        try { call(p); }
        catch (Exception ex) { p.Log.LogError(ex); }
    }

    public override void Load()
    {
        mode = Config.Bind("General","Mode",Mode.Disabled,"Restart after changing mode.").Value;
        trace = Config.Bind("General","TraceMonsterDetails",false,"Trace plate boundaries and cache results.").Value || Passive;
        if (mode == Mode.Disabled || !Enum.IsDefined(typeof(Mode),mode)) return;
        // Run after all plugins have loaded and XUAT has initialized.
        FrameDriver.Startup = Install;
        AddComponent<FrameDriver>();
    }

    record Hook(MethodInfo Target,string Old,Type[] Args,string? Before,string? After);
    static Type Game(string type) => Type.GetType(type + ", Assembly-CSharp",true)!;
    static MethodInfo Exact(Type type,string name,params Type[] args)
    {
        var method = AccessTools.DeclaredMethod(type,name,args);
        if (method == null || method.ReturnType != typeof(void) ||
            !method.GetParameters().Select(x => x.ParameterType).SequenceEqual(args))
            throw new MissingMethodException(type.FullName,name);
        return method;
    }

    void Install()
    {
        bool started = false;
        string step = "preflight";
        try
        {
            var controller = Game("Elements.PartsMonsterDetailTextController");
            var plate = Game("Elements.PartsMonsterDetailTextPlate");
            var dialog = Game("Elements.PartsDialogMonsterDetail");
            Hook[] hooks = {
                new(Exact(controller,"Initialize",typeof(Strings),typeof(int),typeof(int),Game("Elements.PartsEnemyTag+TagUnitInfo")),
                    "SkillDescriptionPatch",new[]{typeof(Strings).MakeByRefType()},nameof(Begin),null),
                new(Exact(plate,"SetText",typeof(string)),"MonsterDetailOverflowPatch",new[]{plate},nameof(BindLabel),nameof(AfterSet)),
                new(Exact(dialog,"InitializeParam",Game("Elements.ParamDialogCommonAbstract")),
                    "MonsterDetailScrollContainerPatch",new[]{dialog},null,nameof(Opened)),
                new(Exact(dialog,"OnDestroy"),"MonsterDetailScrollContainerPatch2",Type.EmptyTypes,null,nameof(Closed))
            };
            BindLayout(plate,dialog);
            Translator = new Bridge();
            var plugins = IL2CPPChainloader.Instance.Plugins;
            plugins.TryGetValue("PriconneTLFixup",out var legacy);
            bool takeover = mode == Mode.TakeOverVerified;
            Assembly? assembly = null;
            if (!Passive && !Ownership.PresenceMatches(takeover, legacy != null)) throw new InvalidOperationException("Legacy presence mismatch");
            if (takeover)
            {
                if (!Ownership.IdentityMatches(legacy!.Metadata.GUID,
                    AccessTools.Property(typeof(BepInPlugin),"Version")?.GetValue(legacy.Metadata)?.ToString(),
                    Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(legacy.Location))), Digest))
                    throw new InvalidOperationException("Legacy identity mismatch");
                assembly = legacy.Instance.GetType().Assembly;
            }
            var removals = new Dictionary<MethodInfo,MethodInfo>();
            foreach (var h in hooks)
            {
                if (h.Target.IsStatic) throw new InvalidOperationException(h.Target.Name);
                if (Passive) continue;
                var info = Harmony.GetPatchInfo(h.Target);
                int count = info == null ? 0 : info.Prefixes.Count + info.Postfixes.Count + info.Transpilers.Count + info.Finalizers.Count + info.ILManipulators.Count;
                if (count != (takeover ? 1 : 0)) throw new InvalidOperationException($"Unexpected patches on {h.Target}");
                if (!takeover) continue;
                bool prefix = h.Before == nameof(Begin);
                var patch = (prefix ? info!.Prefixes : info!.Postfixes).Single();
                var expected = Exact(assembly!.GetType("PriconneTLFixup.Patches."+h.Old,true)!,
                    prefix ? "Prefix" : "Postfix",h.Args);
                if (!Ownership.HookMatches(patch.owner, Owner, expected.IsStatic, patch.PatchMethod == expected))
                    throw new InvalidOperationException(h.Old);
                removals.Add(h.Target,expected);
            }
            var harmony = new Harmony("imaterialc.priconne.bossdesc");
            Translator.Register();
            started = true;
            void Execute(string name,Action action)
            {
                step = name;
                Log.LogInfo("BEGIN "+step);
                action();
                Log.LogInfo("OK "+step);
            }
            int index = 0;
            foreach (var (target,old) in removals)
                Execute($"{++index} Unpatch {target.DeclaringType}.{target.Name} {old.DeclaringType}.{old.Name}",()=>harmony.Unpatch(target,old));
            HarmonyMethod? Patch(string? name) => name == null ? null :
                new HarmonyMethod(AccessTools.Method(typeof(Plugin),name)){before = new[]{Owner}};
            foreach (var h in hooks)
                Execute($"{++index} Patch {h.Target.DeclaringType}.{h.Target.Name} {h.Before} {h.After}",
                    ()=>harmony.Patch(h.Target,Patch(h.Before),Patch(h.After)));
            active = this;
            Log.LogInfo($"Active {mode}");
        }
        catch(Exception e)
        {
            Log.LogError((started ? "PATCH_FAILED. Exit, remove DLL and restart. " : "CONFLICT ") + step + " " + e);
        }
    }

    static void Begin(Component __instance,ref Strings __0)
    {
        var list = __0;
        Run(p => {
            p.Retire(__instance);
            if (list == null || list.Count == 0) return;
            var rows = new string[list.Count];
            for (int i=0;i<rows.Length;i++) if ((rows[i]=list[i]) == null) return;
            var text = Description.Create(rows);
            if (text == null) return;
            p.Track(__instance,text);
            if (!p.Passive && rows.Length > 1)
            {
                var merged = new Strings();
                merged.Add(text.Original);
                list = merged;
            }
        });
        __0 = list;
    }
}

public sealed class FrameDriver : MonoBehaviour
{
    internal static Action? Startup;
    public FrameDriver(IntPtr ptr) : base(ptr) {}
    public void Update()
    {
        var start = Startup;
        Startup = null;
        start?.Invoke();
        Plugin.Run(p=>p.Tick());
    }
}


