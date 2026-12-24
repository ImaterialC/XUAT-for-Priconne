using HarmonyLib;
using Il2CppInterop.Runtime;
using System.Reflection;
using UnityEngine;
using UObject = UnityEngine.Object;

namespace PriconneBossDescFixup;

public sealed partial class Plugin
{
    // Only game interop members are resolved dynamically. No translation cache or callback hooks.
    static readonly Dictionary<(Type,string),PropertyInfo> properties = new();
    static PropertyInfo Property(Type type,string name)
    {
        if (properties.TryGetValue((type,name),out var property)) return property;
        for (Type? t=type;t!=null;t=t.BaseType)
        {
            property = t.GetProperty(name,BindingFlags.DeclaredOnly|BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic);
            if (property != null) return properties[(type,name)] = property;
        }
        throw new MissingMemberException(type.FullName,name);
    }

    static void Require(Type type,params string[] names)
    {
        foreach (string name in names) Property(type,name);
    }

    static T Get<T>(object target,string name) => (T)Property(target.GetType(),name).GetValue(target)!;
    static void Set(object target,string name,object value) => Property(target.GetType(),name).SetValue(target,value);
    static object At(object list,int index) => Property(list.GetType(),"Item").GetValue(list,new object[]{index})!;

    Type labelType = null!;
    object translator = null!, resize = null!;
    MethodInfo ignore = null!, process = null!, setSize = null!, invalidate = null!, updateBars = null!, restrict = null!, move = null!;

    void BindLayout(Type plate,Type controller,Type dialog)
    {
        Require(dialog,"monsterDetailTextController");
        Require(controller,"curUIScrollContent","plateInfos");
        Require(Game("Elements.PartsMonsterDetailTextController+PlateInfo"),"PlateType","Text");
        labelType = Property(plate,"detailText").PropertyType;
        if (labelType != Game("Elements.CustomUILabel")) throw new InvalidOperationException("Unexpected label type");
        Require(labelType,"strTextId","curTextId","mPivot","mHeight","mWidth","mFontSize","mFinalFontSize",
            "mSpacingY","effectiveSpacingY","mShouldBeProcessed","leftAnchor","rightAnchor","topAnchor","bottomAnchor");
        foreach (var name in new[]{"width","height","text","multiLine","maxLineCount","overflowMethod","autoResizeBoxCollider"})
            if (!Property(labelType,name).CanWrite) throw new MissingMemberException(labelType.Name,name);
        var overflow = Property(labelType,"overflowMethod").PropertyType;
        resize = Enum.Parse(overflow,"ResizeHeight");
        if (Convert.ToInt32(resize) != 3) throw new InvalidOperationException("ResizeHeight changed");
        process = Exact(Game("UILabel"),"ProcessText");
        var content = Game("Elements.CustomUIScrollContent");
        Require(content,"curUIScrollView","curUIWrapContent","curUIPanel");
        Require(Game("UIWrapContent"),"cullContent");
        Require(Game("UIPanel"),"mClipOffset");
        var view = Game("UIScrollView");
        Require(view,"isDragging");
        setSize = Exact(content,"SetVariableItemSize",typeof(int),typeof(float));
        invalidate = Exact(view,"InvalidateBounds");
        updateBars = Exact(view,"UpdateScrollbars",typeof(bool));
        move = Exact(view,"MoveRelative",typeof(Vector3));
        restrict = AccessTools.DeclaredMethod(view,"RestrictWithinBounds",new[]{typeof(bool)})
            ?? throw new MissingMethodException(view.Name,"RestrictWithinBounds");
        if (restrict.ReturnType != typeof(bool)) throw new InvalidOperationException("Unexpected scroll API");
        var api = Type.GetType("XUnity.AutoTranslator.Plugin.Core.AutoTranslator, XUnity.AutoTranslator.Plugin.Core",true)!;
        var current = api.GetProperty("Default",BindingFlags.Public|BindingFlags.Static)
            ?? throw new MissingMemberException(api.Name,"Default");
        translator = current.GetValue(null) ?? throw new InvalidOperationException("XUAT unavailable");
        ignore = current.PropertyType.GetMethod("IgnoreTextComponent",new[]{typeof(object)})
            ?? throw new MissingMethodException("IgnoreTextComponent");
    }

    sealed class Physical
    {
        public readonly Component Plate,Label;
        public readonly Transform Parent;
        public readonly Vector3 Position;
        public readonly int Width,Height,Limit;
        public readonly bool Multiline;
        public readonly object Overflow;
        public readonly List<GameObject> Owned = new();
        public readonly List<Row> Rows = new();
        public readonly Dictionary<IntPtr,Metrics> Samples = new();

        public Physical(Component plate,Component label)
        {
            Plate = plate;
            Label = label;
            Parent = label.transform.parent;
            Position = label.transform.localPosition;
            Width = Get<int>(label,"mWidth");
            Height = Get<int>(label,"mHeight");
            Limit = Get<int>(label,"maxLineCount");
            Multiline = Get<bool>(label,"multiLine");
            Overflow = Get<object>(label,"overflowMethod");
            if (Width != 520 || Height != 28 || Position.x != -10 || Position.y != 0 ||
                Get<int>(label,"mFontSize") != 20 || Get<int>(label,"mSpacingY") != 3 ||
                Limit != 0 || Overflow.ToString() != "ShrinkContent" || Get<bool>(label,"autoResizeBoxCollider") ||
                label.name != "DetailLabel" || Parent.name != "TextPlate" || label.transform.childCount != 0 ||
                !string.IsNullOrEmpty(Get<string?>(label,"strTextId")) || Convert.ToInt32(Get<object>(label,"curTextId")) != 0)
                throw new InvalidOperationException("Unverified DetailLabel baseline or text ID");
            foreach (var side in new[]{"leftAnchor","rightAnchor","topAnchor","bottomAnchor"})
                if (Get<Transform?>(Get<object>(label,side),"target") != null)
                    throw new InvalidOperationException("Anchored DetailLabel");
        }

        public void Validate()
        {
            if (!Plate || !Parent || !Label || Label.transform.parent != Parent ||
                Get<Component>(Plate,"detailText") != Label || !Parent.IsChildOf(Plate.transform) ||
                Get<int>(Label,"mWidth") != Width)
                throw new InvalidOperationException("Physical label or viewport changed");
        }
    }

    sealed record Row(Component Body,Component? Marker,Entry Entry);
    readonly record struct Metrics(int Width,int Height,int Font,float Spacing,int Limit,int Overflow,
        bool Multiline,int Pivot,Vector3 Local,Vector3 Scale);

    static Metrics Sample(Component label) => new(Get<int>(label,"mWidth"),Get<int>(label,"mHeight"),
        Get<int>(label,"mFinalFontSize"),Get<float>(label,"effectiveSpacingY"),Get<int>(label,"maxLineCount"),
        Convert.ToInt32(Get<object>(label,"overflowMethod")),Get<bool>(label,"multiLine"),
        Convert.ToInt32(Get<object>(label,"mPivot")),label.transform.localPosition,label.transform.localScale);

    static bool Changed(Physical stack,Component label)
    {
        if (!label || label.transform.parent != stack.Parent || !label.gameObject.activeSelf)
            throw new InvalidOperationException("Detached or inactive row");
        return Get<bool>(label,"mShouldBeProcessed") ||
            !stack.Samples.TryGetValue(label.Pointer,out var prior) || prior != Sample(label);
    }
    const int Indent = 24;

    void Release(Binding b)
    {
        var stack = b.Stack;
        b.Stack = null;
        b.Suspended = false;
        if (stack == null) return;
        foreach (var go in stack.Owned)
        {
            if (!go) continue;
            Run(_=>go.SetActive(false));
            Run(_=>UObject.Destroy(go));
        }
        var label = stack.Label;
        if (!label || label.transform.parent != stack.Parent) return;
        Run(_=>{
            Set(label,"overflowMethod",stack.Overflow);
            Set(label,"multiLine",stack.Multiline);
            Set(label,"maxLineCount",stack.Limit);
            if (Get<int>(label,"mWidth") == stack.Width)
            {
                Set(label,"height",stack.Height);
                label.transform.localPosition = stack.Position;
            }
        });
    }

    void CreateRows(Physical stack,Entry[] entries)
    {
        stack.Rows.Add(new(stack.Label,null,entries[0]));
        if (entries.Length == 1) return;
        var staging = new GameObject("BossDetailStaging");
        try
        {
            staging.SetActive(false);
            for (int i=1;i<entries.Length;i++)
            {
                var entry = entries[i];
                var body = Clone(stack,staging.transform,entry.Text,false,entry.HasSyntheticBullet);
                var marker = entry.HasSyntheticBullet ? Clone(stack,staging.transform,"・",true,false) : null;
                stack.Rows.Add(new(body,marker,entry));
                Trace($"entry={i} source={entry.Kind}/{entry.SourceId} order={entry.DispOrder} label={body.Pointer}");
            }
            foreach (var go in stack.Owned) go.SetActive(true);
        }
        finally { UObject.Destroy(staging); }
    }

    Component Clone(Physical stack,Transform staging,string text,bool marker,bool indent)
    {
        var go = UObject.Instantiate((UObject)stack.Label.gameObject,staging,false).Cast<GameObject>();
        stack.Owned.Add(go);
        go.SetActive(false);
        var proxy = go.GetComponent(Il2CppType.From(labelType));
        var label = (Component)Activator.CreateInstance(labelType,proxy.Pointer)!;
        foreach (var part in label.GetComponents(Il2CppType.From(typeof(Component))))
        {
            if (part.Pointer == label.Pointer || part.Pointer == go.transform.Pointer) continue;
            string type = part.GetIl2CppType().FullName;
            if (type == "UIDragScrollView") part.Cast<Behaviour>().enabled = false;
            else if (type == "UnityEngine.BoxCollider")
                Set(Activator.CreateInstance(Type.GetType(type+", UnityEngine.PhysicsModule",true)!,part.Pointer)!,"enabled",false);
            else throw new InvalidOperationException("Unexpected template component "+type);
        }
        Set(label,"autoResizeBoxCollider",false);
        go.name = marker ? "ShadowBullet" : "DetailLabel";
        go.transform.SetParent(stack.Parent,false);
        if (marker) ignore.Invoke(translator,new object[]{label});
        Configure(label,marker ? Indent : stack.Width-(indent ? Indent : 0));
        Set(label,"text",text);
        return label;
    }

    bool Configure(Component label,int width)
    {
        bool changed = false;
        void Ensure(string name,object expected)
        {
            if (Equals(Get<object>(label,name),expected)) return;
            Set(label,name,expected);
            changed = true;
        }
        Ensure("width",width);
        Ensure("multiLine",true);
        Ensure("maxLineCount",0);
        Ensure("overflowMethod",resize);
        return changed;
    }

    void AttachScroll(Binding b)
    {
        var content = Get<Component>(b.Controller,"curUIScrollContent");
        var wrap = Get<Component>(content,"curUIWrapContent");
        var view = Get<Behaviour>(content,"curUIScrollView");
        if (wrap.GetIl2CppType().FullName != "UIWrapVariableContent")
            throw new InvalidOperationException("Unverified wrap mode");
        b.Content = content;
        b.Cull = Get<bool>(wrap,"cullContent");
        b.Enabled = view.enabled;
        b.Wrap = wrap;
        b.View = view;
    }

    void Reflow(Binding b)
    {
        if (b.Busy || b.LastFrame == Time.frameCount) return;
        b.LastFrame = Time.frameCount;
        b.Busy = true;
        try
        {
            var stack = b.Stack!;
            stack.Validate();
            if (!b.View || !b.Wrap || !b.Content || !stack.Plate.transform.IsChildOf(b.Controller.transform))
                throw new InvalidOperationException("Detached scroll or plate");
            if (!b.View!.enabled) b.View.enabled = true;
            if (Get<bool>(b.Wrap!,"cullContent")) Set(b.Wrap!,"cullContent",false);
            if (b.Settle == 0 && b.Extent > 0 && !stack.Rows.Any(row=>
                Changed(stack,row.Body) || (row.Marker is { } marker && Changed(stack,marker))))
            {
                if (b.Clamp) Refresh(b,stack,b.Extent);
                return;
            }
            float top = stack.Position.y+stack.Height*.5f;
            float left = stack.Position.x-stack.Width*.5f;
            float cursor = top, line = stack.Height;
            SourceKind previous = SourceKind.Comment;
            bool first = true;
            foreach (var row in stack.Rows)
            {
                int indent = row.Entry.HasSyntheticBullet ? Indent : 0;
                int width = stack.Width-indent;
                int height = Measure(row.Body,width,b.Settle>0);
                line = Math.Max(1,Get<int>(row.Body,"mFinalFontSize")+Get<float>(row.Body,"effectiveSpacingY"));
                if (!first) cursor -= LayoutState.Gap(previous,row.Entry.Kind,line);
                if (!bindings.Contains(b) || b.Stack != stack) return;
                Place(row.Body,left+indent,cursor,width,height);
                stack.Samples[row.Body.Pointer] = Sample(row.Body);
                if (row.Marker is { } marker)
                {
                    int bullet = Measure(marker,Indent,b.Settle>0);
                    Place(marker,left,cursor,Indent,bullet);
                    stack.Samples[marker.Pointer] = Sample(marker);
                    height = Math.Max(height,bullet);
                }
                cursor -= height;
                first = false;
                previous = row.Entry.Kind;
            }
            if (b.Settle>0) b.Settle--;
            Refresh(b,stack,LayoutState.Extent(top,cursor,line));
        }
        finally { b.Busy = false; }
    }

    int Measure(Component label,int width,bool settle)
    {
        if (!label || Get<object>(label,"mPivot").ToString() != "Center" ||
            label.transform.localScale != new Vector3(1,1,1))
            throw new InvalidOperationException("Unexpected label geometry");
        if (Configure(label,width) || settle || Get<bool>(label,"mShouldBeProcessed"))
            process.Invoke(label,null);
        int height = Get<int>(label,"mHeight");
        if (height <= 0) throw new InvalidOperationException("Invalid label height");
        return height;
    }

    static void Place(Component label,float left,float top,int width,int height)
    {
        var (x,y) = LayoutState.Place(left,top,width,height,.5f,.5f);
        var t = label.transform;
        var pos = t.localPosition;
        if (pos.x == x && pos.y == y) return;
        pos.x = x;
        pos.y = y;
        t.localPosition = pos;
    }

    void Refresh(Binding b,Physical stack,int extent)
    {
        var view = b.View!;
        bool Valid() => bindings.Contains(b) && b.Stack == stack && b.Failure == null;
        if (!Valid()) return;
        if (extent != b.Extent)
        {
            int old = b.Extent;
            b.Extent = extent;
            b.Clamp |= old == 0 || extent < old;
            var panel = Get<Component>(b.Content!,"curUIPanel");
            float offset = Get<Vector2>(panel,"mClipOffset").y;
            setSize.Invoke(b.Content,new object[]{b.Index,(float)extent});
            if (!Valid()) return;
            float delta = Get<Vector2>(panel,"mClipOffset").y-offset;
            if (old != 0 && delta != 0) move.Invoke(view,new object[]{new Vector3(0,delta,0)});
            invalidate.Invoke(view,null);
            updateBars.Invoke(view,new object[]{true});
            if (Valid() && Get<bool>(b.Wrap!,"cullContent")) Set(b.Wrap!,"cullContent",false);
            Trace($"TEXT index={b.Index} height={extent} previous={old}");
        }
        if (Valid() && b.Clamp && !Get<bool>(view,"isDragging"))
        {
            b.Clamp = false;
            restrict.Invoke(view,new object[]{true});
        }
    }
}
