namespace PriconneBossDescFixup;

internal static class Ownership
{
    public static bool PresenceMatches(bool takeover, bool present) => takeover == present;
    public static bool IdentityMatches(string? guid, string? version, string? sha, string digest) =>
        guid == "PriconneTLFixup" && version == "1.7.0" &&
        string.Equals(sha, digest, StringComparison.OrdinalIgnoreCase);
    public static bool HookMatches(string? owner, string expectedOwner, bool isStatic, bool sameMethod) =>
        owner == expectedOwner && isStatic && sameMethod;
}
