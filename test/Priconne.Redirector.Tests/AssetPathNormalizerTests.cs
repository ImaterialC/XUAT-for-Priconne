using Priconne.Redirector.Core.PathResolution;
using Xunit;

namespace Priconne.Redirector.Tests
{
    public sealed class AssetPathNormalizerTests
    {
        [Fact]
        public void TryNormalize_DirAndFile_NormalizesForwardSlashes()
        {
            bool ok = AssetPathNormalizer.TryNormalize("a\\", "lipsyncothers_lipsync_love_1413.unity3d", out AssetLookupKey? key, out string? reason);

            Assert.True(ok, reason);
            Assert.NotNull(key);
            Assert.Equal("a", key!.Directory);
            Assert.Equal("lipsyncothers_lipsync_love_1413.unity3d", key.FileName);
            Assert.Equal("a/lipsyncothers_lipsync_love_1413.unity3d", key.RelativePath);
            Assert.False(key.IsHexSha1);
        }

        [Fact]
        public void TryNormalize_SingleAssetName_SplitsDirectoryAndFile()
        {
            bool ok = AssetPathNormalizer.TryNormalize("a/storydata_1419001.unity3d", out AssetLookupKey? key, out string? reason);

            Assert.True(ok, reason);
            Assert.NotNull(key);
            Assert.Equal("a", key!.Directory);
            Assert.Equal("storydata_1419001.unity3d", key.FileName);
        }

        [Theory]
        [InlineData("../storydata_0000011.unity3d")]
        [InlineData("a/../../evil.unity3d")]
        [InlineData("/abs/storydata_0000011.unity3d")]
        [InlineData(@"C:\Windows\System32\cmd.exe")]
        [InlineData("bad\0name.unity3d")]
        [InlineData("")]
        public void TryNormalize_RejectsUnsafeOrEmptyPaths(string input)
        {
            bool ok = AssetPathNormalizer.TryNormalize(input, out AssetLookupKey? key, out string? reason);

            Assert.False(ok);
            Assert.Null(key);
            Assert.False(string.IsNullOrEmpty(reason));
        }

        [Fact]
        public void ComputeCacheSha1_MatchesObservedPriconneLocalCacheHash()
        {
            string sha1 = AssetPathNormalizer.ComputeCacheSha1("lipsyncothers_lipsync_love_1413.unity3d");

            Assert.Equal("76033c59a2f164bd4ca4fcc358c9bde54270dbb5", sha1);
            Assert.True(AssetPathNormalizer.IsHexString(sha1, 40));
        }
    }
}
