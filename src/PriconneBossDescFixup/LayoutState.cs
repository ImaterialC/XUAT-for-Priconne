namespace PriconneBossDescFixup;

internal enum SourceKind { Comment, BossSkill, ShadowSkill }

internal sealed record Entry(SourceKind Kind,string Text,int SourceId,int? DispOrder = null,
    bool HasSyntheticBullet = false);

internal static class LayoutState
{
    public static float Gap(SourceKind previous,SourceKind next,float line) =>
        line * (previous == SourceKind.Comment ? 1f :
            previous == SourceKind.ShadowSkill && next == SourceKind.ShadowSkill ? .25f : .75f);

    public static (float X,float Y) Place(float left,float top,int width,int height,float pivotX,float pivotY)
        => (left + width*pivotX, top - height*(1-pivotY));

    public static int Extent(float top,float bottom,float line) =>
        checked((int)Math.Ceiling(top-bottom + line*.5f));
}
