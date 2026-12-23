using PriconneBossDescFixup;
using Xunit;

namespace Priconne.BossDesc.Tests;

public class DescriptionTests
{
    static string? Resolve(string[] plates, Func<string,string?> lookup) =>
        Description.Create(plates)!.Resolve(lookup, _ => { });

    [Fact]
    public void WholeBlockWins()
    {
        var calls = new List<string>();
        Assert.Equal("whole", Resolve(new[] {"a","b"}, s => { calls.Add(s); return "whole"; }));
        Assert.Equal(new[] {"a\nb"}, calls);
    }

    [Theory]
    [InlineData(5, "A\nB\nC\nD\nE")]
    [InlineData(4, null)]
    [InlineData(0, null)]
    public void PlatesRequireCompleteHits(int hits, string? expected)
    {
        var plates = new[] {"a","b","c","d","e"};
        Assert.Equal(expected, Resolve(plates, s =>
        {
            int index = Array.IndexOf(plates,s);
            return index >= 0 && index < hits ? s.ToUpperInvariant() : null;
        }));
    }

    [Fact]
    public void SinglePlateIsNotSearchedTwice()
    {
        int calls = 0;
        Assert.Null(Resolve(new[] {"a"}, _ => { calls++; return null; }));
        Assert.Equal(1,calls);
        Assert.Equal("A", Resolve(new[] {"a"}, _ => "A"));
    }

    [Fact]
    public void InvalidInputsAreRejected()
    {
        Assert.Null(Description.Create(null));
        Assert.Null(Description.Create(Array.Empty<string>()));
        Assert.Null(Description.Create(new[] {"", " \t\n"}));
        Assert.Null(Description.Create(new string[] {"a", null!}));
    }

    [Fact]
    public void PreservesWhitespaceAndLfAndReusesDuplicates()
    {
        var calls = new List<string>();
        var result = Resolve(new[] {"  a\n", "", "b ", "  a\n"}, s =>
        {
            calls.Add(s);
            return s switch { "  a\n" => "  A\n", "b " => "B ", _ => null };
        });
        Assert.Equal("  A\n\n\nB \n  A\n",result);
        Assert.Equal(3,calls.Count);
    }

    [Fact]
    public void IdenticalOrWhitespaceResultsAreMisses()
    {
        Assert.Null(Resolve(new[] {"a","b"}, s => s == "a" ? "a" : " "));
    }
}

public class LayoutTests
{
    [Fact]
    public void IntegerHalfAndCoordinates()
    {
        Assert.Equal((2f, 7f, 9f),LayoutState.Place(2,100,9,10,7));
        Assert.Equal((2f, 100f, 9f),LayoutState.Place(2,100,9,null,7));
    }

    [Fact]
    public void ChangesCoalesceAndRetriggerRefresh()
    {
        var state = new LayoutState();
        state.Schedule(10);
        state.Observe(20,10);
        state.Observe(22,10);
        Assert.False(state.MeasureDue(10));
        Assert.True(state.MeasureDue(11));
        state.Measured(11);
        Assert.False(state.RefreshDue(13));
        state.Observe(24,13);
        Assert.False(state.RefreshDue(14));
        Assert.True(state.MeasureDue(14));
        state.Measured(14);
        Assert.True(state.RefreshDue(17));
        state.Refreshed();
        state.Observe(24,18);
        Assert.False(state.MeasureDue(19));
        Assert.False(state.RefreshDue(19));
    }
}

public class OwnershipTests
{
    [Fact]
    public void PresenceRequiresMatchingMode()
    {
        Assert.True(Ownership.PresenceMatches(false,false));
        Assert.True(Ownership.PresenceMatches(true,true));
        Assert.False(Ownership.PresenceMatches(true,false));
        Assert.False(Ownership.PresenceMatches(false,true));
    }

    [Fact]
    public void IdentityAndEveryHookMustMatch()
    {
        Assert.True(Ownership.IdentityMatches("PriconneTLFixup","1.7.0","abc","ABC"));
        Assert.False(Ownership.IdentityMatches("other","1.7.0","abc","ABC"));
        Assert.False(Ownership.IdentityMatches("PriconneTLFixup","1.7.0.0","abc","ABC"));
        Assert.False(Ownership.IdentityMatches("PriconneTLFixup","1.7.0","bad","ABC"));
        var hooks = Enumerable.Range(0,4).Select(_ => Ownership.HookMatches("owner","owner",true,true)).ToArray();
        Assert.All(hooks, Assert.True);
        Assert.False(Ownership.HookMatches("other","owner",true,true));
        Assert.False(Ownership.HookMatches("owner","owner",false,true));
        Assert.False(Ownership.HookMatches("owner","owner",true,false));
    }
}
