using System;
using System.IO;
using Priconne.Redirector.Core.Bundles;
using Xunit;

namespace Priconne.Redirector.Tests
{
    public sealed class AssetsToolsBundleNormalizerTests : IDisposable
    {
        private readonly string _tempRoot;
        private readonly string _cacheDir;

        public AssetsToolsBundleNormalizerTests()
        {
            _tempRoot = Path.Combine(Path.GetTempPath(), "pr_norm_tests_" + Guid.NewGuid().ToString("N"));
            _cacheDir = Path.Combine(_tempRoot, "cache");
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

        [Fact]
        public void PrepareBundleForLoad_TruncatedOrCorruptBundle_FailsSafeWithoutTempLeaks()
        {
            string badFile = Path.Combine(_tempRoot, "corrupt.unity3d");
            File.WriteAllBytes(badFile, new byte[] { 0x55, 0x6E, 0x69, 0x74, 0x79, 0x46, 0x53, 0x00, 0x01 });

            var normalizer = new AssetsToolsBundleNormalizer(_cacheDir);
            BundleNormalizationResult res = normalizer.PrepareBundleForLoad(badFile, enabled: true);

            Assert.Equal(BundleNormalizationStatus.FailedFallback, res.Status);
            Assert.False(res.IsUsable);
            Assert.False(string.IsNullOrEmpty(res.ErrorCause));
            Assert.False(Directory.Exists(_cacheDir) && Directory.GetFiles(_cacheDir, "*.tmp*").Length > 0);
        }

        [Fact]
        public void PrepareBundleForLoad_Disabled_ReturnsPassThroughDisabled()
        {
            string file = Path.Combine(_tempRoot, "any.unity3d");
            File.WriteAllBytes(file, new byte[] { 1, 2, 3 });

            var normalizer = new AssetsToolsBundleNormalizer(_cacheDir);
            BundleNormalizationResult res = normalizer.PrepareBundleForLoad(file, enabled: false);

            Assert.Equal(BundleNormalizationStatus.PassThroughDisabled, res.Status);
            Assert.True(res.IsUsable);
            Assert.Equal(file, res.ResolvedPath);
        }

        [Fact]
        public void PrepareBundleForLoad_ZeroByteOrMissingFile_FailsSafe()
        {
            var normalizer = new AssetsToolsBundleNormalizer(_cacheDir);

            string missing = Path.Combine(_tempRoot, "missing.unity3d");
            Assert.Equal(BundleNormalizationStatus.FailedFallback, normalizer.PrepareBundleForLoad(missing, true).Status);

            string empty = Path.Combine(_tempRoot, "empty.unity3d");
            File.WriteAllBytes(empty, Array.Empty<byte>());
            Assert.Equal(BundleNormalizationStatus.FailedFallback, normalizer.PrepareBundleForLoad(empty, true).Status);
        }
    }
}
