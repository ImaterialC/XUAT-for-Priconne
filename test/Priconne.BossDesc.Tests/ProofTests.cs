using PriconneBossDescFixup;
using Xunit;

namespace Priconne.BossDesc.Tests;

public class LayoutStateTests
{
    [Theory]
    [InlineData(0, 1, 10f)]
    [InlineData(1, 0, 7.5f)]
    [InlineData(1, 2, 7.5f)]
    [InlineData(2, 2, 2.5f)]
    public void GapTracksEntryKinds(int previous, int next, float expected)
        => Assert.Equal(expected, LayoutState.Gap((SourceKind)previous, (SourceKind)next, 10));

    [Fact]
    public void PlaceUsesMeasuredSizeAndPivot()
    {
        Assert.Equal((6.5f, 97f), LayoutState.Place(2, 100, 9, 10, .5f, .7f));
        Assert.Equal((6.5f, 100f), LayoutState.Place(2, 100, 9, 10, .5f, 1f));
    }

    [Fact]
    public void ExtentAddsHalfLineBottomPadding()
        => Assert.Equal(45, LayoutState.Extent(100, 60, 10));
}

public class OwnershipTests
{
    [Theory]
    [InlineData(false, false, true)]
    [InlineData(true, true, true)]
    [InlineData(true, false, false)]
    [InlineData(false, true, false)]
    public void PresenceMustMatchSelectedMode(bool takeover, bool present, bool expected)
        => Assert.Equal(expected, Ownership.PresenceMatches(takeover, present));

    [Fact]
    public void IdentityRequiresExactPluginAndVersionAndCaseInsensitiveDigest()
    {
        Assert.True(Ownership.IdentityMatches("PriconneTLFixup", "1.7.0", "abc", "ABC"));
        Assert.False(Ownership.IdentityMatches("other", "1.7.0", "abc", "ABC"));
        Assert.False(Ownership.IdentityMatches("PriconneTLFixup", "1.7.0.0", "abc", "ABC"));
        Assert.False(Ownership.IdentityMatches("PriconneTLFixup", "1.7.0", "bad", "ABC"));
    }

    [Fact]
    public void HookMustMatchOwnerStaticnessAndMethodIdentity()
    {
        Assert.True(Ownership.HookMatches("owner", "owner", true, true));
        Assert.False(Ownership.HookMatches("other", "owner", true, true));
        Assert.False(Ownership.HookMatches("owner", "owner", false, true));
        Assert.False(Ownership.HookMatches("owner", "owner", true, false));
    }
}
