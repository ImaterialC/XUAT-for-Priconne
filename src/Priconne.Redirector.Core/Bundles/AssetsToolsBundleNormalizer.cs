using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using AssetsTools.NET;
using AssetsTools.NET.Extra;

namespace Priconne.Redirector.Core.Bundles
{
    public sealed class AssetsToolsBundleNormalizer : IBundlePlatformNormalizer
    {
        public const uint StandaloneWindowsPlatform = 5;
        public const uint StandaloneWindows64Platform = 19;

        private readonly string _cacheDirectory;
        private readonly ConcurrentDictionary<VerdictCacheKey, CachedVerdict> _verdictCache =
            new ConcurrentDictionary<VerdictCacheKey, CachedVerdict>();

        public AssetsToolsBundleNormalizer(string cacheDirectory)
        {
            _cacheDirectory = string.IsNullOrWhiteSpace(cacheDirectory)
                ? throw new ArgumentException("Sidecar cache directory must not be empty", nameof(cacheDirectory))
                : Path.GetFullPath(cacheDirectory);
        }

        public string CacheDirectory => _cacheDirectory;

        public BundleNormalizationResult PrepareBundleForLoad(string sourcePath, bool enabled)
        {
            if (string.IsNullOrWhiteSpace(sourcePath))
            {
                return new BundleNormalizationResult(
                    BundleNormalizationStatus.FailedFallback,
                    string.Empty,
                    null,
                    "Source path is empty");
            }

            if (!enabled)
            {
                return new BundleNormalizationResult(
                    BundleNormalizationStatus.PassThroughDisabled,
                    sourcePath,
                    null,
                    null);
            }

            FileInfo info;
            try
            {
                info = new FileInfo(sourcePath);
                if (!info.Exists)
                {
                    return new BundleNormalizationResult(
                        BundleNormalizationStatus.FailedFallback,
                        sourcePath,
                        null,
                        "File does not exist on disk");
                }

                if (info.Length == 0)
                {
                    return new BundleNormalizationResult(
                        BundleNormalizationStatus.FailedFallback,
                        sourcePath,
                        null,
                        "File is 0 bytes");
                }
            }
            catch (Exception ex)
            {
                return new BundleNormalizationResult(
                    BundleNormalizationStatus.FailedFallback,
                    sourcePath,
                    null,
                    $"{ex.GetType().Name}: {ex.Message}");
            }

            string fullSource = info.FullName;
            var cacheKey = new VerdictCacheKey(fullSource, info.Length, info.LastWriteTimeUtc.Ticks);
            if (_verdictCache.TryGetValue(cacheKey, out CachedVerdict cached))
            {
                if (cached.Status == BundleNormalizationStatus.PassThroughNative)
                {
                    return new BundleNormalizationResult(
                        BundleNormalizationStatus.PassThroughNative,
                        fullSource,
                        cached.Platform,
                        null);
                }

                if (cached.Status == BundleNormalizationStatus.ConvertedFresh ||
                    cached.Status == BundleNormalizationStatus.ConvertedFromCache)
                {
                    if (IsValidNonEmptyFile(cached.ResolvedPath))
                    {
                        return new BundleNormalizationResult(
                            BundleNormalizationStatus.ConvertedFromCache,
                            cached.ResolvedPath,
                            cached.Platform,
                            null);
                    }
                }
            }

            return InspectAndConvert(fullSource, cacheKey);
        }

        private BundleNormalizationResult InspectAndConvert(string fullSource, VerdictCacheKey cacheKey)
        {
            string? tempPath = null;
            var manager = new AssetsManager();

            try
            {
                using (var sourceStream = new FileStream(fullSource, FileMode.Open, FileAccess.Read, FileShare.Read))
                {
                    BundleFileInstance? bunInst = manager.LoadBundleFile(sourceStream, fullSource, unpackIfPacked: true);
                    if (bunInst?.file?.BlockAndDirInfo?.DirectoryInfos == null)
                    {
                        return new BundleNormalizationResult(
                            BundleNormalizationStatus.FailedFallback,
                            fullSource,
                            null,
                            "AssetsTools.NET returned null bundle metadata");
                    }

                    long expectedTotalSize = bunInst.file.Header?.FileStreamHeader?.TotalFileSize ?? 0;
                    if (expectedTotalSize > 0 && sourceStream.Length < expectedTotalSize)
                    {
                        return new BundleNormalizationResult(
                            BundleNormalizationStatus.FailedFallback,
                            fullSource,
                            null,
                            $"Truncated UnityFS bundle (actual={sourceStream.Length} bytes, header TotalFileSize={expectedTotalSize} bytes)");
                    }

                    List<AssetBundleDirectoryInfo> dirInfos = bunInst.file.BlockAndDirInfo.DirectoryInfos;
                    bool needsConversion = false;
                    uint? primaryPlatform = null;
                    var loadedAssets = new List<(int index, AssetsFileInstance inst)>();

                    for (int i = 0; i < dirInfos.Count; i++)
                    {
                        if (!bunInst.file.IsAssetsFile(i))
                        {
                            continue;
                        }

                        AssetsFileInstance? assetsInst = manager.LoadAssetsFileFromBundle(bunInst, i, loadDeps: false);
                        if (assetsInst?.file?.Metadata == null)
                        {
                            return new BundleNormalizationResult(
                                BundleNormalizationStatus.FailedFallback,
                                fullSource,
                                null,
                                $"Failed to read SerializedFile metadata at index {i}");
                        }

                        uint platform = assetsInst.file.Metadata.TargetPlatform;
                        if (primaryPlatform == null)
                        {
                            primaryPlatform = platform;
                        }

                        if (!IsNativeWindowsPlatform(platform))
                        {
                            needsConversion = true;
                        }

                        loadedAssets.Add((i, assetsInst));
                    }

                    if (loadedAssets.Count == 0)
                    {
                        return new BundleNormalizationResult(
                            BundleNormalizationStatus.FailedFallback,
                            fullSource,
                            null,
                            "Bundle contains no readable SerializedFile entries");
                    }

                    if (!needsConversion)
                    {
                        _verdictCache[cacheKey] = new CachedVerdict(BundleNormalizationStatus.PassThroughNative, fullSource, primaryPlatform);
                        return new BundleNormalizationResult(
                            BundleNormalizationStatus.PassThroughNative,
                            fullSource,
                            primaryPlatform,
                            null);
                    }

                    string sidecarPath = BuildSidecarCachePath(fullSource, cacheKey.Length, cacheKey.LastWriteUtcTicks);
                    if (IsValidNonEmptyFile(sidecarPath))
                    {
                        _verdictCache[cacheKey] = new CachedVerdict(BundleNormalizationStatus.ConvertedFromCache, sidecarPath, primaryPlatform);
                        return new BundleNormalizationResult(
                            BundleNormalizationStatus.ConvertedFromCache,
                            sidecarPath,
                            primaryPlatform,
                            null);
                    }

                    Directory.CreateDirectory(_cacheDirectory);

                    for (int i = 0; i < loadedAssets.Count; i++)
                    {
                        var (dirIndex, assetsInst) = loadedAssets[i];
                        if (!IsNativeWindowsPlatform(assetsInst.file.Metadata.TargetPlatform))
                        {
                            assetsInst.file.Metadata.TargetPlatform = StandaloneWindowsPlatform;
                            dirInfos[dirIndex].Replacer = new ContentReplacerFromAssets(assetsInst.file);
                        }
                    }

                    tempPath = Path.Combine(
                        _cacheDirectory,
                        $"{Path.GetFileName(sidecarPath)}.tmp.{Process.GetCurrentProcess().Id}.{Thread.CurrentThread.ManagedThreadId}.{Guid.NewGuid():N}");

                    using (var uncompressedStream = new MemoryStream())
                    {
                        using (var uncompressedWriter = new AssetsFileWriter(uncompressedStream))
                        {
                            bunInst.file.Write(uncompressedWriter);
                            uncompressedStream.Position = 0;

                            var repackedBundle = new AssetBundleFile();
                            using (var repackedReader = new AssetsFileReader(uncompressedStream))
                            {
                                repackedBundle.Read(repackedReader);
                                using (var outStream = new FileStream(tempPath, FileMode.Create, FileAccess.Write, FileShare.None))
                                using (var outWriter = new AssetsFileWriter(outStream))
                                {
                                    repackedBundle.Pack(outWriter, AssetBundleCompressionType.LZ4);
                                }

                                repackedBundle.Close();
                            }
                        }
                    }

                    if (!IsValidNonEmptyFile(tempPath))
                    {
                        TryDeleteFile(tempPath);
                        return new BundleNormalizationResult(
                            BundleNormalizationStatus.FailedFallback,
                            fullSource,
                            primaryPlatform,
                            "Packed sidecar bundle output was empty");
                    }

                    MoveOverwriteAtomic(tempPath, sidecarPath);
                    tempPath = null;

                    _verdictCache[cacheKey] = new CachedVerdict(BundleNormalizationStatus.ConvertedFresh, sidecarPath, primaryPlatform);
                    return new BundleNormalizationResult(
                        BundleNormalizationStatus.ConvertedFresh,
                        sidecarPath,
                        primaryPlatform,
                        null);
                }
            }
            catch (Exception ex)
            {
                if (tempPath != null)
                {
                    TryDeleteFile(tempPath);
                }

                return new BundleNormalizationResult(
                    BundleNormalizationStatus.FailedFallback,
                    fullSource,
                    null,
                    $"{ex.GetType().Name}: {ex.Message}");
            }
            finally
            {
                try
                {
                    manager.UnloadAll(true);
                }
                catch (Exception)
                {
                    // Ignore cleanup failures
                }
            }
        }

        private string BuildSidecarCachePath(string fullSource, long length, long lastWriteUtcTicks)
        {
            string identity = $"{fullSource.ToLowerInvariant()}|{length}|{lastWriteUtcTicks}";
            string hashHex;
            using (SHA256 sha = SHA256.Create())
            {
                byte[] hash = sha.ComputeHash(Encoding.UTF8.GetBytes(identity));
                var sb = new StringBuilder(16);
                for (int i = 0; i < 8; i++)
                {
                    sb.Append(hash[i].ToString("x2"));
                }

                hashHex = sb.ToString();
            }

            string baseName = Path.GetFileName(fullSource);
            return Path.Combine(_cacheDirectory, $"{baseName}.{hashHex}.win32.unity3d");
        }

        private static bool IsNativeWindowsPlatform(uint targetPlatform)
        {
            return targetPlatform == StandaloneWindowsPlatform ||
                   targetPlatform == StandaloneWindows64Platform;
        }

        private static bool IsValidNonEmptyFile(string path)
        {
            try
            {
                var fi = new FileInfo(path);
                return fi.Exists && fi.Length > 0;
            }
            catch (Exception)
            {
                return false;
            }
        }

        private static void MoveOverwriteAtomic(string sourceTempPath, string destinationPath)
        {
            File.Move(sourceTempPath, destinationPath, overwrite: true);
        }

        private static void TryDeleteFile(string path)
        {
            try
            {
                if (File.Exists(path))
                {
                    File.Delete(path);
                }
            }
            catch (Exception)
            {
                // Ignore temp cleanup failure
            }
        }

        private readonly struct VerdictCacheKey : IEquatable<VerdictCacheKey>
        {
            public VerdictCacheKey(string fullPath, long length, long lastWriteUtcTicks)
            {
                FullPath = fullPath;
                Length = length;
                LastWriteUtcTicks = lastWriteUtcTicks;
            }

            public string FullPath { get; }
            public long Length { get; }
            public long LastWriteUtcTicks { get; }

            public bool Equals(VerdictCacheKey other)
            {
                return Length == other.Length &&
                       LastWriteUtcTicks == other.LastWriteUtcTicks &&
                       string.Equals(FullPath, other.FullPath, StringComparison.OrdinalIgnoreCase);
            }

            public override bool Equals(object? obj)
            {
                return obj is VerdictCacheKey other && Equals(other);
            }

            public override int GetHashCode()
            {
                unchecked
                {
                    int hash = StringComparer.OrdinalIgnoreCase.GetHashCode(FullPath);
                    hash = (hash * 397) ^ Length.GetHashCode();
                    hash = (hash * 397) ^ LastWriteUtcTicks.GetHashCode();
                    return hash;
                }
            }
        }

        private readonly struct CachedVerdict
        {
            public CachedVerdict(BundleNormalizationStatus status, string resolvedPath, uint? platform)
            {
                Status = status;
                ResolvedPath = resolvedPath;
                Platform = platform;
            }

            public BundleNormalizationStatus Status { get; }
            public string ResolvedPath { get; }
            public uint? Platform { get; }
        }
    }
}
