namespace PriconneBossDescFixup;

internal sealed class Description
{
    public readonly string[] Plates;
    public readonly string Original;
    public Description(string[] plates)
    {
        Plates = plates;
        Original = string.Join("\n", plates);
    }

    public static Description? Create(string[]? plates) =>
        plates == null || plates.Length == 0 || plates.Any(s => s == null) ||
        plates.All(string.IsNullOrWhiteSpace) ? null : new Description(plates);

    public string? Resolve(Func<string,string?> lookup, Action<string> trace)
    {
        string? Read(string text, string layer)
        {
            var result = lookup(text);
            bool hit = !string.IsNullOrWhiteSpace(result) && result != text;
            trace(layer + (hit ? " HIT" : " MISS"));
            return hit ? result : null;
        }
        var whole = Read(Original, "Layer1");
        if (whole != null || Plates.Length == 1) return whole;
        var parts = (string[])Plates.Clone();
        for (int i = 0; i < parts.Length; i++)
        {
            if (string.IsNullOrWhiteSpace(parts[i])) continue;
            int previous = Array.IndexOf(Plates, Plates[i], 0, i);
            if (previous >= 0)
            {
                parts[i] = parts[previous];
                continue;
            }
            var value = Read(parts[i], $"Layer2[{i}]");
            if (value == null) return null;
            parts[i] = value;
        }
        return string.Join("\n", parts);
    }
}
