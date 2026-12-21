using System.Collections.Generic;
using Priconne.Redirector.Core.Diagnostics;
using Priconne.Redirector.Core.PathResolution;
using Xunit;

namespace Priconne.Redirector.Tests
{
    public sealed class DeleteProtectionAndLoggingTests
    {
        [Fact]
        public void IsPathInsideDirectory_PreventsSiblingPrefixTrap()
        {
            string root = @"C:\Game\BepInEx\Translation\en\RedirectedResources";

            Assert.True(AssetPathNormalizer.IsPathInsideDirectory(
                @"c:\game\bepinex\translation\en\redirectedresources\Manual\storydata_1.unity3d", root));
            Assert.False(AssetPathNormalizer.IsPathInsideDirectory(
                @"C:\Game\BepInEx\Translation\en\RedirectedResources2\storydata_1.unity3d", root));
        }

        [Fact]
        public void FormatDuplicateWarnings_IncludesAttributionUsedIgnoredAndCapSummary()
        {
            var dup1 = new DuplicateResolution(
                "storydata_1.unity3d",
                new IndexedAssetEntry("storydata_1.unity3d", "Manual/storydata_1.unity3d", @"C:\r\Manual\storydata_1.unity3d", 10, new FolderRank(1, "Manual", 1, "Manual/storydata_1.unity3d"), "aa"),
                new[]
                {
                    new IndexedAssetEntry("storydata_1.unity3d", "Auto/storydata_1.unity3d", @"C:\r\Auto\storydata_1.unity3d", 10, new FolderRank(4, "Auto", 1, "Auto/storydata_1.unity3d"), "aa")
                });
            var dup2 = new DuplicateResolution(
                "storydata_2.unity3d",
                dup1.Winner,
                dup1.Ignored);

            IReadOnlyList<string> lines = RedirectorLogFormatter.FormatDuplicateWarnings(new[] { dup1, dup2 }, maxWarningsLogged: 1);

            Assert.Equal(2, lines.Count);
            Assert.Contains("[PrincessRedirector:Index]", lines[0]);
            Assert.Contains("USED", lines[0]);
            Assert.Contains("IGNORED", lines[0]);
            Assert.Contains("1 additional duplicate bundle warning(s) omitted", lines[1]);
        }

        [Fact]
        public void AssetTraceFormatter_FiltersByRegexAndHandlesInvalidPattern()
        {
            var formatter = new AssetTraceFormatter("lipsync|storydata");
            Assert.Null(formatter.FilterError);
            Assert.True(formatter.MatchesFilter("lipsyncothers_lipsync_love_1413.unity3d"));
            Assert.False(formatter.MatchesFilter("bg_0001.unity3d"));

            var broken = new AssetTraceFormatter("[unclosed");
            Assert.NotNull(broken.FilterError);
            Assert.True(broken.MatchesFilter("bg_0001.unity3d"));
        }
    }
}
