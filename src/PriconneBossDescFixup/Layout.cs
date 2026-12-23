using System.Reflection;
using HarmonyLib;
using Il2CppInterop.Runtime;
using UnityEngine;

namespace PriconneBossDescFixup;

public sealed partial class Plugin
{
    internal sealed class Panel
    {
        public readonly Component Controller;
        public readonly Description Text;
        public Component? Plate, Label;
        public bool Seen, Ready;
        public readonly LayoutState Layout = new();
        public int Deadline = Time.frameCount + 10;
        public Panel(Component controller, Description text) => (Controller,Text) = (controller,text);
    }

    readonly List<Panel> panels = new();
    PropertyInfo detail = null!, height = null!, overflow = null!, control = null!, content = null!, scroll = null!;
    MethodInfo press = null!;
    Il2CppSystem.Type dragType = null!;

    void BindLayout(Type plate,Type dialog)
    {
        static PropertyInfo Prop(Type type,string name) =>
            AccessTools.Property(type,name) ?? throw new MissingMemberException(type.FullName,name);
        detail = Prop(plate,"detailText");
        height = Prop(detail.PropertyType,"height");
        overflow = Prop(detail.PropertyType,"overflowMethod");
        control = Prop(dialog,"monsterDetailTextController");
        content = Prop(control.PropertyType,"curUIScrollContent");
        scroll = Prop(content.PropertyType,"curUIScrollView");
        var drag = Game("UIDragScrollView");
        dragType = Il2CppType.From(drag);
        press = Exact(drag,"CallOnPress");
        if (!overflow.CanWrite || !overflow.PropertyType.IsEnum || height.PropertyType != typeof(int))
            throw new InvalidOperationException("Label layout mismatch");
    }

    static string Escape(string text) => text.Replace("\r","\\r").Replace("\n","\\n");
    void Track(Component controller,Description text)
    {
        panels.Add(new Panel(controller,text));
        if (trace) Trace($"Initialize controller={controller.Pointer} count={text.Plates.Length} " +
            string.Join(" | ",text.Plates.Select((s,i)=>$"[{i}:{s.Length}]{Escape(s)}")));
    }
    void Retire(Component controller) => panels.RemoveAll(x=>!x.Controller || x.Controller.Pointer == controller.Pointer);
    internal Panel? Find(Component label) => panels.Find(x=>x.Label && x.Label!.Pointer == label.Pointer &&
        x.Controller && x.Plate && x.Plate!.transform.IsChildOf(x.Controller.transform));

    static void BindLabel(Component __instance,string __0) => Run(p=>{
        var entry = p.panels.FindLast(x=>x.Controller && __instance.transform.IsChildOf(x.Controller.transform));
        if (entry == null) return;
        entry.Label = null;
        entry.Ready = entry.Seen = false;
        entry.Plate = __instance;
        entry.Deadline = Time.frameCount + 10;
        p.Trace($"SetText match={__0 == entry.Text.Original} text={(p.trace ? Escape(__0 ?? "") : "")}");
        if (p.detail.GetValue(__instance) is not Component label || !label) return;
        p.panels.RemoveAll(x=>x!=entry && x.Label && x.Label!.Pointer == label.Pointer);
        entry.Label = label;
    });

    static void AfterSet(Component __instance) => Run(p=>{
        var x = p.panels.Find(e=>e.Plate && e.Plate!.Pointer == __instance.Pointer);
        if (p.Passive || x == null || !x.Label) return;
        p.overflow.SetValue(x.Label,Enum.ToObject(p.overflow.PropertyType,3));
        x.Ready = true;
        x.Layout.Schedule(Time.frameCount);
    });

    static void Opened(Component __instance) => Run(p=>{
        if (p.Passive || p.control.GetValue(__instance) is not Component c || !c) return;
        if (p.content.GetValue(c) is Component view && view &&
            p.scroll.GetValue(view) is Behaviour b && b) b.enabled = true;
    });

    static void Closed(Component __instance) => Run(p=>{
        if (p.control.GetValue(__instance) is Component c && c) p.Retire(c);
        p.panels.RemoveAll(x=>!x.Controller || x.Controller.transform.IsChildOf(__instance.transform));
    });

    internal void Tick()
    {
        if (panels.Count == 0) return;
        int now = Time.frameCount;
        for (int i = panels.Count-1; i>=0; i--)
        {
            var x = panels[i];
            try
            {
                if (!x.Seen && x.Deadline >= 0 && now >= x.Deadline)
                {
                    Trace("No matching label callback observed within 10 frames");
                    x.Deadline = -1;
                }
                if (!x.Controller || !x.Controller.gameObject.activeInHierarchy ||
                    (x.Ready && (!x.Label || !x.Plate || !x.Plate!.gameObject.activeInHierarchy ||
                     !x.Plate.transform.IsChildOf(x.Controller.transform))))
                {
                    panels.RemoveAt(i);
                    continue;
                }
                if (!x.Ready) continue;
                int h = (int)height.GetValue(x.Label)!;
                x.Layout.Observe(h,now);
                if (x.Layout.MeasureDue(now))
                {
                    Position(x.Plate!.transform,h);
                    x.Layout.Measured(now);
                }
                if (x.Layout.RefreshDue(now))
                {
                    x.Layout.Refreshed();
                    Refresh(x.Plate!);
                }
            }
            catch (Exception ex)
            {
                panels.Remove(x);
                Log.LogError(ex);
            }
        }
    }

    void Position(Transform plate,int h)
    {
        var parent = plate.parent;
        if (!parent) return;
        Transform? anchor = null;
        for (int i=0;i<parent.childCount;i++)
        {
            var child = parent.GetChild(i);
            if (!child || child.Pointer == plate.Pointer || !child.gameObject.activeInHierarchy) continue;
            if (anchor == null || child.position.y < anchor.position.y) anchor = child;
        }
        if (!anchor) { Trace("No layout anchor"); return; }
        var pos = plate.localPosition;
        var placed = LayoutState.Place(pos.x,pos.y,pos.z,anchor!.localPosition.y,h);
        pos.y = placed.Y;
        plate.localPosition = pos;
    }

    void Refresh(Component plate)
    {
        var seen = new HashSet<IntPtr>();
        void Notify(Component drag)
        {
            if (drag && seen.Add(drag.Pointer))
                press.Invoke(Activator.CreateInstance(press.DeclaringType!,drag.Pointer),null);
        }
        Notify(plate.GetComponentInChildren(dragType));
        if (plate.transform.parent) Notify(plate.transform.parent.GetComponentInChildren(dragType));
        Notify(plate.GetComponent(dragType));
    }
}
