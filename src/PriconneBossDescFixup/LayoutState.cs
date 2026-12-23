namespace PriconneBossDescFixup;

internal sealed class LayoutState
{
    int height = -1, measure = -1, drag = -1;
    public static float PositionY(float anchorY, int height) => anchorY - height / 2;
    public static (float X, float Y, float Z) Place(float x, float y, float z, float? anchorY, int height) =>
        (x, anchorY.HasValue ? PositionY(anchorY.Value, height) : y, z);
    public void Schedule(int now) { measure = now + 1; drag = -1; }
    public void Observe(int currentHeight, int now)
    {
        if (height == currentHeight) return;
        height = currentHeight;
        if (measure < 0) measure = now + 1;
        drag = -1;
    }
    public bool MeasureDue(int now)
    {
        if (measure < 0 || now < measure) return false;
        measure = -1;
        return true;
    }
    public void Measured(int now) => drag = now + 3;
    public bool RefreshDue(int now) => drag >= 0 && now >= drag;
    public void Refreshed() => drag = -1;
}
