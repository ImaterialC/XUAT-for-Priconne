using System.Reflection;
using Il2CppInterop.Runtime.InteropTypes;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using UnityEngine;
using Strings = Il2CppSystem.Collections.Generic.List<string>;

namespace PriconneBossDescFixup;

public sealed partial class Plugin
{
    MethodInfo initialize = null!;
    readonly List<Binding> bindings = new();
    bool recovering;

    sealed class Binding
    {
        public readonly Component Dialog,Controller;
        public readonly Entry[] Entries;
        public readonly object?[] Original;
        public Physical? Stack;
        public Component? Content,Wrap;
        public Behaviour? View;
        public ScrollBarState? Bar;
        public bool SkipBar;
        public bool Cull,Enabled,Initializing = true,Busy,Suspended,Clamp;
        public int Index = -1,Extent,Settle,LastFrame = -1;
        public string? Failure;
        public Binding(Component dialog,Component controller,Entry[] entries,object?[] original)
            => (Dialog,Controller,Entries,Original) = (dialog,controller,entries,original);
    }

    static void AddLayoutHooks(List<Hook> hooks,Type plate,Type controller)
    {
        var items = typeof(Il2CppReferenceArray<>).MakeGenericType(Game("Elements.CustomUIScrollContentObject"));
        hooks.Add(new(Exact(controller,"callbackContentSetData",items,typeof(int)),"",Type.EmptyTypes,
            nameof(StartCallback),null,nameof(EndCallback)));
        hooks.Add(new(Exact(plate,"setAllPartsDisable"),"",Type.EmptyTypes,nameof(Suspend),null));
        hooks.Add(new(Exact(plate,"SetHeader",typeof(string)),"",Type.EmptyTypes,nameof(ChangeRole),null));
        hooks.Add(new(Exact(plate,"SetEnemyTags",Game("Elements.Data.MasterEnemyTagData+EnemyTagData"),
            typeof(int),Game("Elements.PartsEnemyTag+TagUnitInfo")),"",Type.EmptyTypes,nameof(ChangeRole),null));
        hooks.Add(new(Exact(plate,"OnDestroy"),"",Type.EmptyTypes,nameof(DestroyPlate),null));
    }

    static void Begin(Component __instance,ref Strings __0,int __1,int __2,object? __3,out Binding? __state)
    {
        var original = __0;
        Binding? next = null;
        Strings? replacement = null;
        Run(p=>{
            if (p.recovering) return;
            foreach (var old in p.bindings.Where(b=>b.Controller == __instance).ToArray()) p.Retire(old);
            var scope = source;
            if (scope == null || !Eligible(scope) || scope.Data is not { } capture)
            {
                p.Trace("Native Initialize outside captured dialog");
                return;
            }
            bool complete = capture.Complete;
            capture.Complete = false;
            if (!complete || capture.Invalid || capture.Controller != __instance ||
                capture.Rows == null || original == null || capture.Rows.Pointer != original.Pointer ||
                !capture.Expected.SequenceEqual(Snapshot(original)) || capture.Parts.Count == 0 ||
                capture.Parts[0].Entry.Kind != SourceKind.Comment)
            {
                p.Log.LogWarning("Native Initialize: incomplete capture or changed controller/list");
                return;
            }
            var root = scope.Dialog.transform;
            while (root && root.name != "DialogCommonBig(Clone)") root = root.parent;
            if (!root) { p.Trace("Native Initialize outside observed big dialog"); return; }
            var entries = capture.Parts.Select(c=>c.Entry).ToArray();
            entries[0] = entries[0] with { SourceId = __2 };
            var single = new Strings();
            single.Add(entries[0].Text);
            p.Trace($"Initialize controller={__instance.Pointer} unit={__2} entries={entries.Length}");
            next = new Binding(scope.Dialog,__instance,entries,new object?[]{original,__1,__2,__3});
            p.bindings.Add(next);
            replacement = single;
        });
        __state = next;
        if (replacement != null) __0 = replacement;
    }

    static void Initialized(Binding? __state)
    {
        if (__state is not { } b) return;
        Run(p=>p.Guard(b,()=>{
            if (b.Stack == null || b.Suspended)
                throw new InvalidOperationException($"TEXT label={Identity(b.Stack?.Label)} suspended={b.Suspended} index={b.Index}");
            int index = TextIndex(b);
            if (b.Index != index)
                throw new InvalidOperationException($"TEXT index={b.Index} expected {index}");
            p.AttachScroll(b);
            p.Reflow(b);
        }));
    }

    static void EndInitialize(Binding? __state,Exception? __exception)
    {
        if (__state is not { } b) return;
        b.Initializing = false;
        if (__exception != null) b.Failure = "Native Initialize threw: "+__exception.Message;
    }

    static int TextIndex(Binding b)
    {
        var infos = Get<object>(b.Controller,"plateInfos");
        int count = Get<int>(infos,"Count");
        if (count < 1) throw new InvalidOperationException($"plateInfos.Count={count} expected terminal TEXT");
        var last = At(infos,count-1);
        var type = Get<object>(last,"PlateType");
        if (type.ToString() != "TEXT")
            throw new InvalidOperationException($"plateInfos[{count-1}].PlateType={type} expected TEXT");
        var text = Get<string?>(last,"Text");
        if (text != b.Entries[0].Text)
            throw new InvalidOperationException($"plateInfos[{count-1}].Text differs from comment, length={text?.Length} expected {b.Entries[0].Text.Length}");
        for (int i=0;i<count-1;i++)
        {
            var before = Get<object>(At(infos,i),"PlateType");
            if (before.ToString() is not ("HEADER" or "ENEMY_TAG"))
                throw new InvalidOperationException($"plateInfos[{i}].PlateType={before} expected HEADER or ENEMY_TAG");
        }
        return count-1;
    }

    sealed class Callback
    {
        public readonly Callback? Parent = callback;
        public Binding? Owner;
        public int Index;
        public IntPtr Plate;
        public bool Bound;
    }
    [ThreadStatic] static Callback? callback;

    static void StartCallback(Component __instance,object __0,int __1,out Callback __state)
    {
        var cycle = new Callback { Index=__1 };
        callback = __state = cycle;
        Run(p=>{
            var b = p.bindings.Find(x=>x.Controller == __instance);
            if (b == null) return;
            cycle.Owner = b;
            p.Guard(b,()=>{
                int length = Get<int>(__0,"Length");
                if (length != 1) throw new InvalidOperationException($"callback plate array Length={length} expected 1");
                cycle.Plate = ((Il2CppObjectBase)At(__0,0)).Pointer;
            });
        });
    }

    static void EndCallback(Callback? __state,Exception? __exception)
    {
        if (__state == null) return;
        callback = __state.Parent;
        if (__state.Owner is not { } b) return;
        if (__exception != null || (__state.Index == b.Index && !__state.Bound) ||
            (b.Suspended && b.Stack?.Plate.Pointer == __state.Plate))
            b.Failure ??= $"TEXT callback index={__state.Index} TEXT index={b.Index} plate={__state.Plate} "+
                $"bound={__state.Bound} suspended={b.Suspended} exception={__exception?.Message ?? "<none>"}";
    }

    static void BindLabel(Component __instance,string __0,out Binding? __state)
    {
        __state = null;
        if (callback is not { Owner: { } b } cycle)
        {
            Run(p=>{
                var bound = p.bindings.Find(x=>x.Stack?.Plate == __instance);
                if (bound != null) bound.Failure ??= $"SetText plate={__instance.Pointer} callback owner=<missing>";
            });
            return;
        }
        __state = b;
        Run(p=>p.Guard(b,()=>{
            int index = TextIndex(b);
            bool child = __instance.transform.IsChildOf(b.Controller.transform);
            if (cycle.Plate != __instance.Pointer || cycle.Index != index || __0 != b.Entries[0].Text || !child)
                throw new InvalidOperationException($"SetText plate={__instance.Pointer} expected {cycle.Plate}, "+
                    $"index={cycle.Index} expected {index}, textMatchesComment={__0 == b.Entries[0].Text}, IsChildOf(controller)={child}");
            b.Index = cycle.Index;
            var label = Get<Component>(__instance,"detailText");
            if (b.Stack is { } old && (old.Plate != __instance || old.Label != label))
                p.Release(b);
            if (b.Stack == null) b.Stack = new Physical(__instance,label);
            else CheckTextId(label,"SetText rebind");
            b.Stack.Validate();
            b.Suspended = false;
        }));
    }

    static void AfterSet(Binding? __state)
    {
        if (__state is not { } b) return;
        Run(p=>p.Guard(b,()=>{
            var stack = b.Stack!;
            CheckTextId(stack.Label,"SetText postfix");
            if (stack.Rows.Count == 0) p.CreateRows(stack,b.Entries);
            b.Suspended = false;
            if (callback != null) callback.Bound = true;
            if (!b.Busy) b.Settle = 2;
        }));
    }

    static void Suspend(Component __instance) => Run(p=>{
        foreach (var b in p.bindings)
            if (b.Stack?.Plate == __instance) b.Suspended = true;
    });

    static void ChangeRole(Component __instance) => Run(p=>{
        foreach (var b in p.bindings.ToArray())
            if (b.Stack?.Plate == __instance) p.Guard(b,()=>p.Release(b));
    });

    static void DestroyPlate(Component __instance) => ChangeRole(__instance);

    static void Closed(Component __instance) => Run(p=>{
        foreach (var b in p.bindings.Where(b=>b.Dialog == __instance).ToArray()) p.Retire(b);
    });

    void Guard(Binding b,Action action)
    {
        if (b.Failure != null || !bindings.Contains(b)) return;
        try { action(); }
        catch (Exception ex) { b.Failure = ex.GetBaseException().Message; }
    }

    void Retire(Binding b)
    {
        if (!bindings.Remove(b)) return;
        b.Bar?.Restore();
        Release(b);
        if (b.Wrap) Run(_=>Set(b.Wrap!,"cullContent",b.Cull));
        if (b.View) Run(_=>b.View!.enabled = b.Enabled);
    }

    internal void Tick()
    {
        if (bindings.Count == 0) return;
        foreach (var b in bindings.ToArray())
        {
            if (!bindings.Contains(b) || b.Initializing || b.Busy) continue;
            if (!b.Dialog || !b.Controller) { Retire(b); continue; }
            Guard(b,()=>{
                if (b.Stack == null || b.Suspended || !b.Stack.Plate || !b.Stack.Plate.gameObject.activeSelf)
                    throw new InvalidOperationException($"TEXT plate={Identity(b.Stack?.Plate)} suspended={b.Suspended} "+
                        $"activeSelf={(b.Stack != null && b.Stack.Plate ? b.Stack.Plate.gameObject.activeSelf.ToString() : "<missing>")}");
                Reflow(b);
            });
            if (b.Failure == null || !bindings.Contains(b)) continue;
            // Native initialization and any nested callbacks have unwound. One attempt, no recapture.
            Log.LogWarning("Restoring original monster rows: "+b.Failure);
            Retire(b);
            recovering = true;
            try { initialize.Invoke(b.Controller,b.Original); }
            catch (Exception ex) { Log.LogError("Native recovery failed: "+ex); }
            finally { recovering = false; }
        }
    }
}
