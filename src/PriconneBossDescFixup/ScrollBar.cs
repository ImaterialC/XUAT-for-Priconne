using UnityEngine;

namespace PriconneBossDescFixup;

public sealed partial class Plugin
{
    // ScrollBar is a sibling of ScrollView. curUIScrollBarWidget is WrapScrollBar
    // inside the clipped view and participates in content bounds, not the visible track.
    sealed class BarPart
    {
        public readonly Behaviour Part;
        readonly bool enabled,activeSelf;
        readonly float? alpha;

        public BarPart(Behaviour part,bool sprite)
        {
            Part = part;
            activeSelf = part.gameObject.activeSelf;
            enabled = part.enabled;
            if (sprite) alpha = Get<float>(part,"alpha");
        }

        public bool Show()
        {
            bool changed = false;
            if (!Part.gameObject.activeSelf) { Part.gameObject.SetActive(true); changed = true; }
            if (!Part.enabled) { Part.enabled = true; changed = true; }
            if (alpha.HasValue && Get<float>(Part,"alpha") < 1f)
            {
                Set(Part,"alpha",1f);
                changed = true;
            }
            return changed;
        }

        public void Restore()
        {
            if (!Part) return;
            if (alpha.HasValue) Set(Part,"alpha",alpha.Value);
            if (Part.enabled != enabled) Part.enabled = enabled;
            if (Part.gameObject.activeSelf != activeSelf) Part.gameObject.SetActive(activeSelf);
        }
    }

    sealed class ScrollBarState
    {
        readonly Behaviour view;
        readonly BarPart bar,thumb,track;
        readonly object previousMode,always;
        readonly bool disconnected;

        public ScrollBarState(Behaviour view,Behaviour control)
        {
            this.view = view;
            var vertical = Get<Component?>(view,"verticalScrollBar");
            var fg = Get<Behaviour>(control,"foregroundWidget");
            var bg = Get<Behaviour>(control,"backgroundWidget");
            if ((vertical && vertical != control) || Get<Component?>(view,"horizontalScrollBar") ||
                control.transform.parent != view.transform.parent || !fg || !bg ||
                !fg.transform.IsChildOf(control.transform) || !bg.transform.IsChildOf(control.transform))
                throw new InvalidOperationException($"Unexpected wiring: vertical={Identity(vertical)} bar={Identity(control)} "+
                    $"foreground={Identity(fg)} background={Identity(bg)}");
            disconnected = !vertical;
            previousMode = Get<object>(view,"showScrollBars");
            always = Enum.Parse(previousMode.GetType(),"Always");
            bar = new(control,false);
            thumb = new(fg,true);
            track = new(bg,true);
        }

        public bool Hidden => bar.Part && (!bar.Part.gameObject.activeSelf || !bar.Part.enabled);

        public bool Show(Behaviour control)
        {
            if (control != bar.Part)
                throw new InvalidOperationException($"curUIScrollBar changed from {Identity(bar.Part)} to {Identity(control)}");
            var vertical = Get<Component?>(view,"verticalScrollBar");
            if (vertical && vertical != bar.Part)
                throw new InvalidOperationException($"verticalScrollBar changed to {Identity(vertical)}");
            bool changed = false;
            if (!vertical) { Set(view,"verticalScrollBar",bar.Part); changed = true; }
            if (!Equals(Get<object>(view,"showScrollBars"),always))
            {
                Set(view,"showScrollBars",always);
                changed = true;
            }
            changed |= bar.Show();
            changed |= thumb.Show();
            changed |= track.Show();
            return changed;
        }

        public void Restore()
        {
            Run(_=>{
                if (!view) return;
                if (Equals(Get<object>(view,"showScrollBars"),always)) Set(view,"showScrollBars",previousMode);
                if (disconnected && Get<Component?>(view,"verticalScrollBar") == bar.Part)
                    Set(view,"verticalScrollBar",null);
            });
            Run(_=>thumb.Restore());
            Run(_=>track.Restore());
            Run(_=>bar.Restore());
        }
    }

    void TraceScrollBar(Binding b,string phase)
    {
        if (!trace || b.SkipBar) return;
        Run(_=>{
            var view = b.View!;
            var bar = Get<Behaviour>(b.Content!,"curUIScrollBar");
            if (!bar) { Trace($"ScrollBar {phase} curUIScrollBar=<missing>"); return; }
            string Sprite(string name)
            {
                var part = Get<Behaviour>(bar,name);
                return part ? $"{part.gameObject.activeSelf}/{part.enabled}/{Get<float>(part,"alpha")}" : "<missing>";
            }
            Trace($"ScrollBar {phase} vertical={Identity(Get<Component?>(view,"verticalScrollBar"))} bar={Identity(bar)} "+
                $"showScrollBars={Get<object>(view,"showScrollBars")} activeSelf={bar.gameObject.activeSelf} "+
                $"activeInHierarchy={bar.gameObject.activeInHierarchy} enabled={bar.enabled} alpha={Get<float>(bar,"alpha")} "+
                $"barSize={Get<float>(bar,"barSize")} active/enabled/alpha foreground={Sprite("foregroundWidget")} "+
                $"background={Sprite("backgroundWidget")} mBounds={Get<object>(view,"mBounds")}");
        });
    }

    bool SyncScrollBar(Binding b)
    {
        if (b.SkipBar) return false;
        try
        {
            var view = b.View!;
            // Ask NGUI about the full view, including HEADER and ENEMY_TAG. On the first
            // inactive layout pass its bounds may still reflect the single native row.
            bool overflow = Get<bool>(view,"shouldMoveVertically");
            if (!overflow)
            {
                float height = Get<Vector4>(Get<Component>(b.Content!,"curUIPanel"),"mClipRange").w;
                var sizes = Get<object?>(b.Controller,"plateSizeList");
                int total = b.Extent;
                if (sizes != null && Get<int>(sizes,"Count") > b.Index)
                    for (int i=0;i<b.Index;i++) total += (int)At(sizes,i);
                overflow = height > 0 && total > height;
            }
            if (!overflow)
            {
                if (b.Bar == null) return false;
                b.Bar.Restore();
                b.Bar = null;
                Trace("ScrollBar restored: shouldMoveVertically=False");
                return true;
            }
            var control = Get<Behaviour>(b.Content!,"curUIScrollBar");
            if (!control) throw new InvalidOperationException("curUIScrollBar=<missing>");
            if (b.Bar == null) TraceScrollBar(b,"overflow");
            b.Bar ??= new ScrollBarState(view,control);
            return b.Bar.Show(control);
        }
        catch (Exception ex)
        {
            // A missing or changed bar must not interrupt the working text stack or drag.
            b.SkipBar = true;
            b.Bar?.Restore();
            b.Bar = null;
            Log.LogWarning("Leaving scrollbar native: "+ex.GetBaseException().Message);
            return false;
        }
    }
}
