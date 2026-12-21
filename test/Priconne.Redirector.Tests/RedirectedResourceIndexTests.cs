using System;
using System.IO;
using Priconne.Redirector.Core.PathResolution;
using Xunit;

namespace Priconne.Redirector.Tests
{
    public sealed class RedirectedResourceIndexTests : IDisposable
    {
        private readonly string _tempRoot;

        public RedirectedResourceIndexTests()
        {
            _tempRoot = Path.Combine(Path.GetTempPath(), "pr_index_tests_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_tempRoot);
        }

        public void Dispose()
        {
            try
            {
                if (Directory.Exists(_tempRoot))
                {
                    Directory.Delete(_tempRoot, true);
                }
            }
            catch (Exception)
            {
            }
        }

        private string WriteFile(string relativePath, string content = "bundle-bytes")
        {
            string full = Path.Combine(_tempRoot, relativePath.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(full)!);
            File.WriteAllText(full, content);
            return full;
        }

        [Fact]
        public void Build_ResolvesDuplicatesByFolderPriority_NotAlphabetical()
        {
            WriteFile("Auto/storydata_2005011.unity3d", "auto");
            WriteFile("Global/storydata_2005011.unity3d", "global");
            string manualPath = WriteFile("Manual/storydata_2005011.unity3d", "manual");
            string customPath = WriteFile("Proofread/lipsyncothers_lipsync_love_1413.unity3d", "custom");
            WriteFile("Auto/lipsyncothers_lipsync_love_1413.unity3d", "auto-lipsync");
            WriteFile("a/storydata_2005011.unity3d", "cdn-dir");

            RedirectedResourceIndex index = RedirectedResourceIndex.Build(
                _tempRoot,
                enableRecursiveSubfolderIndex: true,
                folderPriorityOrder: FolderPriorityMatcher.DefaultPriorityOrder,
                ignoredFolderNamesCsv: "_disabled, _backup");

            Assert.Equal(2, index.Duplicates.Count);

            Assert.True(AssetPathNormalizer.TryNormalize("a", "storydata_2005011.unity3d", out AssetLookupKey? storyKey, out _));
            LookupResult storyHit = index.Resolve(storyKey!, allowDynamicFlatRootLookup: false);
            Assert.True(storyHit.Found);
            Assert.Equal(manualPath, storyHit.FullPath);

            Assert.True(AssetPathNormalizer.TryNormalize("a", "lipsyncothers_lipsync_love_1413.unity3d", out AssetLookupKey? lipKey, out _));
            LookupResult lipHit = index.Resolve(lipKey!, allowDynamicFlatRootLookup: false);
            Assert.True(lipHit.Found);
            Assert.Equal(customPath, lipHit.FullPath);
        }

        [Fact]
        public void Build_TieBreaksByShallowestDepthThenOrdinalIgnoreCase()
        {
            string shallow = WriteFile("Manual/Z_sub/storydata_1.unity3d", "d2");
            string top = WriteFile("Manual/storydata_1.unity3d", "d1");
            WriteFile("Manual/A_archive/storydata_1.unity3d", "d2-a");

            Assert.NotEqual(top, shallow);

            RedirectedResourceIndex index = RedirectedResourceIndex.Build(
                _tempRoot,
                true,
                FolderPriorityMatcher.DefaultPriorityOrder,
                null);

            DuplicateResolution dup = Assert.Single(index.Duplicates);
            Assert.Equal("Manual/storydata_1.unity3d", dup.Winner.RelativePath);
            Assert.Equal(2, dup.Ignored.Count);
            Assert.Equal("Manual/A_archive/storydata_1.unity3d", dup.Ignored[0].RelativePath);
            Assert.Equal("Manual/Z_sub/storydata_1.unity3d", dup.Ignored[1].RelativePath);
        }

        [Fact]
        public void Build_SkipsIgnoredFoldersDocsAndZeroByteFiles()
        {
            WriteFile("!!Index.md", "# index");
            WriteFile("Manual/lipsync_love_1413.lipsync.json", "{}");
            WriteFile("_disabled/storydata_999.unity3d", "disabled");
            WriteFile(".git/storydata_888.unity3d", "git");
            WriteFile("Manual/storydata_000.unity3d", string.Empty);
            string valid = WriteFile("Global/storydata_123.unity3d", "ok");

            RedirectedResourceIndex index = RedirectedResourceIndex.Build(
                _tempRoot,
                true,
                FolderPriorityMatcher.DefaultPriorityOrder,
                "_disabled, _backup");

            Assert.Equal(1, index.IndexedCount);
            Assert.Single(index.ZeroByteFiles);

            Assert.True(AssetPathNormalizer.TryNormalize("a", "storydata_123.unity3d", out AssetLookupKey? key, out _));
            Assert.Equal(valid, index.Resolve(key!, false).FullPath);
        }

        [Fact]
        public void Resolve_SupportsSha1ReverseLookupAndDynamicFlatRootFallback()
        {
            WriteFile("Manual/lipsyncothers_lipsync_love_1413.unity3d", "ok");
            RedirectedResourceIndex index = RedirectedResourceIndex.Build(_tempRoot, true, null, null);

            string sha1 = AssetPathNormalizer.ComputeCacheSha1("lipsyncothers_lipsync_love_1413.unity3d");
            Assert.True(index.TryResolveLogicalNameFromSha1(sha1, out string? logical));
            Assert.Equal("lipsyncothers_lipsync_love_1413.unity3d", logical);

            Assert.True(AssetPathNormalizer.TryNormalize(sha1, out AssetLookupKey? shaKey, out _));
            LookupResult shaHit = index.Resolve(shaKey!, false);
            Assert.True(shaHit.Found);
            Assert.Equal(LookupSource.IndexedSha1Reverse, shaHit.Source);

            // Drop a new flat file post-scan
            string dropped = WriteFile("storydata_dynamic.unity3d", "new");
            Assert.True(AssetPathNormalizer.TryNormalize("storydata_dynamic.unity3d", out AssetLookupKey? dynKey, out _));
            LookupResult dynHit = index.Resolve(dynKey!, allowDynamicFlatRootLookup: true);
            Assert.True(dynHit.Found);
            Assert.Equal(LookupSource.DynamicFlatRoot, dynHit.Source);
            Assert.Equal(dropped, dynHit.FullPath);
        }
    }
}
