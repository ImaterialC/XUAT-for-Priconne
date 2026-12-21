namespace Priconne.Redirector.Core.Bundles
{
    public enum BundleNormalizationStatus
    {
        PassThroughNative,
        PassThroughDisabled,
        ConvertedFromCache,
        ConvertedFresh,
        FailedFallback
    }

    public readonly struct BundleNormalizationResult
    {
        public BundleNormalizationResult(
            BundleNormalizationStatus status,
            string resolvedPath,
            uint? detectedPlatform,
            string? errorCause)
        {
            Status = status;
            ResolvedPath = resolvedPath;
            DetectedPlatform = detectedPlatform;
            ErrorCause = errorCause;
        }

        public BundleNormalizationStatus Status { get; }
        public string ResolvedPath { get; }
        public uint? DetectedPlatform { get; }
        public string? ErrorCause { get; }

        public bool IsUsable => Status != BundleNormalizationStatus.FailedFallback;
    }

    public interface IBundlePlatformNormalizer
    {
        BundleNormalizationResult PrepareBundleForLoad(string sourcePath, bool enabled);
    }
}
