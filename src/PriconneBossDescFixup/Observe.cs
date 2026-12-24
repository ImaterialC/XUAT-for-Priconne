using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using HarmonyLib;
using Il2CppInterop.Runtime;
using Il2CppInterop.Runtime.InteropTypes;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using UnityEngine;
using Strings = Il2CppSystem.Collections.Generic.List<string>;

namespace PriconneBossDescFixup;

public sealed partial class Plugin
{
    sealed class Observer
    {
        readonly Plugin plugin;
        static Observer? current;
        readonly Harmony patches = new("imaterialc.priconne.bossdesc.observe");
        const string Dialog = "Elements.PartsDialogMonsterDetail";
        const string Controller = "Elements.PartsMonsterDetailTextController";
        const string Plate = "Elements.PartsMonsterDetailTextPlate";
        long sequence, generation;
        public Observer(Plugin plugin) => this.plugin = plugin;

        public void Install()
        {
            current = this;
            void Probe(string owner, string name, Type result, params string[] parameters)
            {
                try
                {
                    Type Resolve(string key) => key switch
                    {
                        "int" => typeof(int), "ref int" => typeof(int).MakeByRefType(),
                        "string" => typeof(string), "bool" => typeof(bool), "rows" => typeof(Strings),
                        "enemy" => Game("Elements.Data.MasterEnemyParameter+EnemyParameter"),
                        "tag" => Game("Elements.PartsEnemyTag+TagUnitInfo"),
                        "skills" => typeof(Il2CppSystem.Collections.Generic.List<>).MakeGenericType(Game(Dialog+"+BossSkillDescription")),
                        "items" => typeof(Il2CppReferenceArray<>).MakeGenericType(Game("Elements.CustomUIScrollContentObject")),
                        _ => Game("Elements."+key)
                    };
                    var args = parameters.Select(Resolve).ToArray();
                    var method = AccessTools.DeclaredMethod(Game(owner),name,args);
                    if (method == null || method.IsStatic || method.ReturnType != result ||
                        !method.GetParameters().Select(p=>p.ParameterType).SequenceEqual(args))
                        throw new MissingMethodException(owner,name);
                    HarmonyMethod Patch(string hook) => new(AccessTools.Method(typeof(Observer),hook));
                    bool order = name == "getBossSkillDescription";
                    var prefix = Patch(order ? nameof(OrderBefore) : nameof(Before));
                    prefix.before = new[]{Owner};
                    var postfix = Patch(order ? nameof(OrderAfter) : result == typeof(void) ? nameof(After) : nameof(Returned));
                    patches.Patch(method,prefix,postfix,finalizer:Patch(nameof(Close)));
                    plugin.Log.LogInfo($"Observe installed {owner}.{name}");
                }
                catch (Exception ex) { plugin.Log.LogWarning($"Observe unavailable {owner}.{name} {ex}"); }
            }

            var none = typeof(void);
            var rows = typeof(Strings);
            foreach (var entry in new[]{"InitializeParam","InitializeGuest"})
                Probe(Dialog,entry,none,"ParamDialogCommonAbstract");
            foreach (var entry in new[]{"InitializeRoboLlama","initializeRageLegion","initializeTrialBattle",
                "initializeStoryRaidEvent","initializeMiroku","initializeArachneBattle","initializeEmpress"})
                Probe(Dialog,entry,none,"ParamDialogMonsterDetail");
            Probe(Dialog,"OnDestroy",none);
            Probe(Dialog,"createDetailStringList",rows,"Data.MasterUnitEnemyData+UnitEnemyData","enemy");
            Probe(Dialog,"createGuestDetailStringList",rows,"string","enemy","int");
            Probe(Dialog,"commentToLineStringList",rows,"string");
            Probe(Dialog,"noColorStringToLineStringList",rows,"string","bool");
            Probe(Dialog,"colorStringToLineStringList",rows,"string");
            Probe(Dialog,"createBossSkillDescription",rows,"int","int");
            Probe(Dialog,"createShadowSkillDescription",rows,"enemy","int");
            Probe(Dialog,"addBossSkillDescription",none,"skills","int","string");
            Probe(Dialog,"getBossSkillDescription",typeof(string),"int","string","ref int");
            Probe(Controller,"Initialize",none,"rows","int","int","tag");
            Probe(Controller,"callbackContentSetData",none,"items","int");
            Probe(Plate,"SetText",none,"string");
            Probe(Plate,"SetHeader",none,"string");
            Probe(Plate,"SetEnemyTags",none,"Data.MasterEnemyTagData+EnemyTagData","int","tag");
            Probe(Plate,"setAllPartsDisable",none);
            Probe(Plate,"OnDestroy",none);
        }

        sealed class Session
        {
            public long Number;
            public Component? DialogRef, Control;
            public readonly Dictionary<IntPtr,Component> Plates = new();
            public readonly Dictionary<(IntPtr,string,string),(string Last,int Count)> Samples = new();
        }

        readonly List<Session> live = new();
        [ThreadStatic] static Call? top;
        sealed record Call(Call? Parent,Session Panel,Component Self,string Name,long Id,int Depth);

        static void Safe(Action action)
        {
            try { action(); }
            catch (Exception ex)
            {
                try { current?.plugin.Log.LogWarning("Observe unavailable "+ex.GetBaseException().Message); }
                catch { /* Diagnostics must never affect native execution. */ }
            }
        }

        static void Before(Component __instance,MethodBase __originalMethod,object[] __args,out Call? __state)
        {
            var previous = top;
            Safe(()=>current!.Enter(__instance,__originalMethod,__args));
            __state = ReferenceEquals(previous,top) ? null : top;
        }

        // Keep Harmony's argument array away from the native ref parameter.
        static void OrderBefore(Component __instance,MethodBase __originalMethod,int __0,string __1,out Call? __state)
            => Before(__instance,__originalMethod,new object[]{__0,__1},out __state);
        static void OrderAfter(Call? __state,string __result,int __2)
            => Safe(()=>current!.Finish(__state,"order="+__2+" result="+Value(__result)));
        static void Returned(Call? __state,object? __result)
            => Safe(()=>current!.Finish(__state,"result="+Value(__result)));
        static void After(Call? __state,object[] __args)
            => Safe(()=>current!.Finish(__state,__state?.Name is "Initialize" or "addBossSkillDescription"
                ? "effective="+Value(__args[0]) : ""));

        static void Close(Call? __state,Exception? __exception)
        {
            if (__state == null) return;
            top = __state.Parent;
            Safe(()=>{
                if (__exception != null) current!.Emit(__state,"exception",__exception.GetType().Name);
                if (__state.Name != "OnDestroy") return;
                var panel = __state.Panel;
                var key = __state.Self.Pointer;
                if (panel.DialogRef?.Pointer == key) current!.Retire(panel);
                else
                {
                    Forget(panel,key);
                    if (panel.Plates.Count == 0 && panel.Control == null && panel.DialogRef == null)
                        current!.Retire(panel);
                }
            });
        }

        static void Forget(Session panel,IntPtr key)
        {
            panel.Plates.Remove(key);
            foreach (var k in panel.Samples.Keys.Where(k=>k.Item1==key).ToArray()) panel.Samples.Remove(k);
        }

        void Retire(Session panel)
        {
            live.Remove(panel);
            plugin.Trace($"end init={panel.Number} counts="+string.Join(" ",panel.Samples.Select(p=>$"{p.Key}={p.Value.Count}")));
        }

        void Enter(Component self,MethodBase method,object[] args)
        {
            var owner = method.DeclaringType!.FullName;
            var name = method.Name;
            foreach (var old in live.ToArray())
            {
                if ((old.Control is not null && !old.Control) || (old.DialogRef is not null && !old.DialogRef))
                    Retire(old);
                else
                {
                    foreach (var pair in old.Plates.Where(p=>!p.Value).ToArray()) Forget(old,pair.Key);
                    if (old.Plates.Count == 0 && old.Control == null && old.DialogRef == null) Retire(old);
                }
            }
            var control = owner == Controller ? self : owner == Dialog ? Read(self,"monsterDetailTextController") as Component : null;
            var panel = live.LastOrDefault(p=>p.DialogRef?.Pointer == self.Pointer ||
                (control != null && p.Control?.Pointer == control.Pointer));
            if (owner == Plate)
                panel = top?.Panel ?? live.LastOrDefault(p=>p.Control && self.transform.IsChildOf(p.Control!.transform))
                    ?? live.LastOrDefault(p=>p.Plates.ContainsKey(self.Pointer));
            if (owner == Controller && panel == null && top?.Panel.DialogRef != null) panel = top.Panel;
            if (panel == null)
            {
                panel = new Session();
                live.Add(panel);
            }
            if (owner == Dialog) panel.DialogRef = self;
            if (control != null) panel.Control = control;
            if (name == "Initialize")
            {
                if (panel.Number != 0) Retire(panel);
                if (!live.Contains(panel)) live.Add(panel);
                panel.Samples.Clear();
                panel.Plates.Clear();
                panel.Number = ++generation;
            }
            if (owner == Plate)
            {
                foreach (var prior in live.Where(p=>p!=panel && p.Plates.ContainsKey(self.Pointer)))
                    Forget(prior,self.Pointer);
                panel.Plates[self.Pointer] = self;
            }
            var call = new Call(top,panel,self,name,++sequence,(top?.Depth ?? -1)+1);
            top = call;
            Emit(call,"before","args="+string.Join(" | ",args.Select(Value)));
        }

        void Finish(Call? call,string detail)
        {
            if (call == null) return;
            if (call.Name != "OnDestroy" && call.Panel.DialogRef == call.Self && Read(call.Self,"monsterDetailTextController") is Component c)
                call.Panel.Control = c;
            Emit(call,"after",detail);
        }

        void Emit(Call call,string stage,string detail)
        {
            var p = call.Panel;
            var self = call.Self;
            if (stage != "exception" && !(stage == "after" && call.Name == "OnDestroy"))
            {
                if (call.Name == "Initialize" || (call.Name == "callbackContentSetData" && stage == "after"))
                    detail += " infos="+Value(Read(self,"plateInfos"))+" sizes="+Value(Read(self,"plateSizeList"));
                if (p.Plates.ContainsKey(self.Pointer)) detail += Geometry(self,p.Control);
                else if (call.Name is "Initialize" or "callbackContentSetData") detail += Scroll(self,null);
            }
            var key = (self.Pointer,call.Name,stage);
            p.Samples.TryGetValue(key,out var prev);
            int count = prev.Count+1;
            p.Samples[key] = (detail,count);
            if (count > 2 && detail == prev.Last)
            {
                if (count % 32 != 0) return;
                detail = "unchanged";
            }
            plugin.Trace($"seq={++sequence} call={call.Id} depth={call.Depth} caller={call.Parent?.Name}#{call.Parent?.Id} "+
                $"dialog={Id(p.DialogRef)} controller={Id(p.Control)} init={p.Number} self={Id(self)} "+
                $"{call.Name} {stage} n={count} {detail}");
        }

        const string Missing = "<unavailable>";
        static object? Read(object? obj,string member)
        {
            if (obj == null) return Missing;
            try
            {
                var property = AccessTools.Property(obj.GetType(),member);
                return property == null ? Missing : property.GetValue(obj);
            }
            catch { return Missing; }
        }

        static string Id(object? obj) => obj is Il2CppObjectBase proxy ? $"0x{proxy.Pointer:X}" : obj?.ToString() ?? "null";
        static string Fields(object? obj,string names) =>
            string.Join(" ",names.Split(' ').Select(n=>n+"="+Id(Read(obj,n))));

        static string Value(object? obj)
        {
            if (obj == null) return "null";
            if (obj is string s)
            {
                if (ReferenceEquals(s,Missing)) return Missing;
                var preview = s[..Math.Min(180,s.Length)].Replace("\\","\\\\").Replace("\r","\\r")
                    .Replace("\n","\\n").Replace("\t","\\t").Replace("\u3000","\\u3000").Replace("\"","\\\"");
                return $"len={s.Length} sha256={Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(s)))} \"{preview}\"";
            }
            var type = obj.GetType();
            if (type.Name == "PlateInfo") return Fields(obj,"_PlateType_k__BackingField _StartIndex_k__BackingField")+
                " text="+Value(Read(obj,"_Text_k__BackingField"));
            if (type.Name == "BossSkillDescription") return Fields(obj,"DispOrder")+" lines="+Value(Read(obj,"Lines"));
            if (type.Name == "UnitEnemyData") return Fields(obj,"_unit_id")+" comment="+Value(Read(obj,"_comment"));
            if (type.Name == "EnemyParameter") return Fields(obj,"_enemy_id _unit_id");
            if (obj is Component component) return $"{Id(obj)}@{PathOf(component.transform)}";
            if (type.IsGenericType && (type.GetGenericTypeDefinition() == typeof(Il2CppSystem.Collections.Generic.List<>) ||
                type.GetGenericTypeDefinition() == typeof(Il2CppReferenceArray<>)))
            {
                var count = Read(obj,type.GetGenericTypeDefinition() == typeof(Il2CppReferenceArray<>) ? "Length" : "Count");
                var item = AccessTools.Property(type,"Item");
                if (count is not int length || item == null) return Id(obj)+Missing;
                var rows = new StringBuilder($"{Id(obj)} count={length}");
                for (int i=0;i<Math.Min(length,128);i++)
                {
                    rows.Append($" [{i}]");
                    try { rows.Append(Value(item.GetValue(obj,new object[]{i}))); }
                    catch { rows.Append(Missing); }
                }
                if (length>128) rows.Append(" truncated");
                return rows.ToString();
            }
            return Id(obj);
        }

        static string PathOf(Transform node)
        {
            var parts = new Stack<string>();
            for (var t=node;t && parts.Count<48;t=t.parent) parts.Push(t.name);
            return string.Join("/",parts);
        }

        static string Pose(Component c) => $"{Id(c)}@{PathOf(c.transform)} active={c.gameObject.activeSelf}/"+
            $"{c.gameObject.activeInHierarchy} local={c.transform.localPosition} scale={c.transform.localScale}";

        static string Geometry(Component plate,Component? control)
        {
            var label = Read(plate,"detailText") as Component;
            var info = " plate="+Pose(plate)+" label=";
            if (!label) return info+Missing+Scroll(control,plate);
            info += Pose(label!)+" "+Fields(label,"mPivot mWidth mHeight mFont mTrueTypeFont mFontSize mFinalFontSize "+
                "mSpacingX mSpacingY mUseFloatSpacing mFloatSpacingX mFloatSpacingY mOverflow mMaxLineCount "+
                "mCalculatedSize mScale mShouldBeProcessed autoResizeBoxCollider")+" raw="+Value(Read(label,"mText"));
            foreach (var side in new[]{"leftAnchor","rightAnchor","topAnchor","bottomAnchor"})
                info += $" {side}("+Fields(Read(label,side),"target relative absolute")+")";
            return info+Scroll(control,label);
        }

        static string Scroll(Component? control,Component? start)
        {
            var content = Read(control,"curUIScrollContent");
            var view = Read(content,"curUIScrollView");
            var panel = Read(content,"curUIPanel") as Component ?? Read(view,"mPanel") as Component;
            var wrap = Read(content,"curUIWrapContent") as Component;
            var area = Read(content,"dragArea") as GameObject;
            var collider = Read(content,"dragAreaCollider") as Component;
            var info = new StringBuilder(" scroll="+Id(content)+" "+Fields(content,
                "curUIScrollView curUIScrollBar curUIWrapContent dragArea dragAreaCollider contentOffset"));
            info.Append(" view "+Fields(view,"mCalculatedBounds mBounds mDragStarted disableDragIfFits"));
            info.Append(" panel="+Id(panel)+" "+Fields(panel,"mClipping mClipRange mClipOffset"));
            info.Append(" wrap="+(wrap ? wrap!.GetIl2CppType().FullName : Missing)+" "+Fields(wrap,"cullContent itemSize"));
            var visited = new HashSet<IntPtr>();
            void Walk(Transform? node)
            {
                for (var t=node;t != null && visited.Count<48 && visited.Add(t.Pointer);t=t.parent)
                {
                    info.Append($" node={t.name}#{Id(t)} layer={t.gameObject.layer} active={t.gameObject.activeInHierarchy}");
                    foreach (var kind in new[]{"UIDragScrollView, Assembly-CSharp","UnityEngine.Collider, UnityEngine.PhysicsModule"})
                    {
                        try
                        {
                            var type = Type.GetType(kind,true)!;
                            foreach (var part in t.GetComponents(Il2CppType.From(type)))
                            {
                                var actual = part.GetIl2CppType().FullName;
                                info.Append($" {actual}#{Id(part)}");
                                if (kind.StartsWith("UIDrag",StringComparison.Ordinal))
                                {
                                    info.Append(" "+Fields(Activator.CreateInstance(type,part.Pointer),"enabled scrollView mScroll"));
                                    continue;
                                }
                                var proxy = Activator.CreateInstance(type,part.Pointer);
                                info.Append(" "+Fields(proxy,"enabled"));
                                if (actual == "UnityEngine.BoxCollider")
                                {
                                    var box = Activator.CreateInstance(Type.GetType(actual+", UnityEngine.PhysicsModule",true)!,part.Pointer);
                                    info.Append(" "+Fields(box,"center size"));
                                    if (panel && Read(box,"center") is Vector3 center && Read(box,"size") is Vector3 size)
                                    {
                                        info.Append(ViewBox(panel!.transform,t,center,size));
                                        continue;
                                    }
                                }
                                if (panel && Read(proxy,"bounds") is Bounds bounds)
                                    info.Append(ViewBox(panel!.transform,null,bounds.center,bounds.size));
                                else info.Append(" viewport="+Missing);
                            }
                        }
                        catch (Exception ex) { info.Append($" {kind} {Missing} {ex.GetBaseException().Message}"); }
                    }
                }
            }
            Walk(start?.transform);
            Walk(area?.transform);
            Walk(collider?.transform);
            return info.ToString();
        }

        static string ViewBox(Transform viewport,Transform? local,Vector3 center,Vector3 size)
        {
            float left=float.PositiveInfinity, bottom=left, right=float.NegativeInfinity, upper=right;
            for (int i=0;i<8;i++)
            {
                var point = new Vector3(center.x+((i&1)==0 ? -.5f : .5f)*size.x,
                    center.y+((i&2)==0 ? -.5f : .5f)*size.y,center.z+((i&4)==0 ? -.5f : .5f)*size.z);
                var p = viewport.InverseTransformPoint(local == null ? point : local.TransformPoint(point));
                left=Math.Min(left,p.x);
                right=Math.Max(right,p.x);
                bottom=Math.Min(bottom,p.y);
                upper=Math.Max(upper,p.y);
            }
            return $" viewportCenter=({(left+right)/2},{(bottom+upper)/2}) extents=({(right-left)/2},{(upper-bottom)/2})";
        }
    }
}
