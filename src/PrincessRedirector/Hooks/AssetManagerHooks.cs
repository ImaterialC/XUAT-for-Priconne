using System;
using System.IO;
using HarmonyLib;
using Priconne.Redirector.Core.Bundles;
using Priconne.Redirector.Core.Diagnostics;
using Priconne.Redirector.Core.PathResolution;
using PrincessRedirector.Configuration;
using PrincessRedirector.Diagnostics;
using PrincessRedirector.Runtime;

namespace PrincessRedirector.Hooks
{
    internal static class AssetManagerHooks
    {
        private const string TargetTypeName = "Cute.AssetManager";

        [ThreadStatic]
        private static int _reentrancyDepth;

        private static RedirectorConfig? _config;
        private static RedirectorLog? _log;
        private static Func<RedirectedResourceIndex>? _getIndex;
        private static IBundlePlatformNormalizer? _normalizer;
        private static RedirectedPathTracker? _tracker;
        private static AssetTraceFormatter? _traceFormatter;

        public static void Register(
            Harmony harmony,
            RedirectorConfig config,
            RedirectorLog log,
            RedirectorHealthReport report,
            Func<RedirectedResourceIndex> getIndex,
            IBundlePlatformNormalizer normalizer,
            RedirectedPathTracker tracker,
            AssetTraceFormatter traceFormatter)
        {
            _config = config;
            _log = log;
            _getIndex = getIndex;
            _normalizer = normalizer;
            _tracker = tracker;
            _traceFormatter = traceFormatter;

            bool enabled = config.Enabled.Value;
            var finalizer = new HarmonyMethod(typeof(AssetManagerHooks), nameof(ExitScopeFinalizer));

            DefensivePatchRunner.TryPatch(
                harmony,
                report,
                log,
                "AssetManagerHook:5arg",
                enabled,
                TargetTypeName,
                t => t.GetMethod(
                    "BuildAssetLocalCachePath",
                    new[] { typeof(string), typeof(string), typeof(bool), typeof(bool), typeof(bool) }),
                prefix: new HarmonyMethod(typeof(AssetManagerHooks), nameof(Prefix_DirFile_5Arg)),
                finalizer: finalizer);

            DefensivePatchRunner.TryPatch(
                harmony,
                report,
                log,
                "AssetManagerHook:4arg",
                enabled,
                TargetTypeName,
                t => t.GetMethod(
                    "BuildAssetLocalCachePath",
                    new[] { typeof(string), typeof(bool), typeof(bool), typeof(bool) }),
                prefix: new HarmonyMethod(typeof(AssetManagerHooks), nameof(Prefix_AssetName_4Arg)),
                finalizer: finalizer);

            DefensivePatchRunner.TryPatch(
                harmony,
                report,
                log,
                "AssetManagerHook:Prein2",
                enabled,
                TargetTypeName,
                t => t.GetMethod(
                    "BuildAssetLocalCachePathPreinSupported",
                    new[] { typeof(string), typeof(string) }),
                prefix: new HarmonyMethod(typeof(AssetManagerHooks), nameof(Prefix_Prein_2Arg)),
                finalizer: finalizer);

            DefensivePatchRunner.TryPatch(
                harmony,
                report,
                log,
                "AssetManagerHook:Prein1",
                enabled,
                TargetTypeName,
                t => t.GetMethod(
                    "BuildAssetLocalCachePathPreinSupported",
                    new[] { typeof(string) }),
                prefix: new HarmonyMethod(typeof(AssetManagerHooks), nameof(Prefix_Prein_1Arg)),
                finalizer: finalizer);
        }

        private static bool Prefix_DirFile_5Arg(
            string _directory,
            string _filename,
            bool _isPreinAssetBundle,
            bool _isAssetNameOnly,
            bool _isSaveForDownload,
            ref string __result,
            ref bool __state)
        {
            return HandleRequest(
                "BuildAssetLocalCachePath(5)",
                _directory,
                _filename,
                _isPreinAssetBundle,
                _isAssetNameOnly,
                _isSaveForDownload,
                useCombinedSingleArg: false,
                ref __result,
                ref __state);
        }

        private static bool Prefix_AssetName_4Arg(
            string _assetName,
            bool _isPreinAssetBundle,
            bool _isAssetNameOnly,
            bool _isSaveForDownload,
            ref string __result,
            ref bool __state)
        {
            return HandleRequest(
                "BuildAssetLocalCachePath(4)",
                null,
                _assetName,
                _isPreinAssetBundle,
                _isAssetNameOnly,
                _isSaveForDownload,
                useCombinedSingleArg: true,
                ref __result,
                ref __state);
        }

        private static bool Prefix_Prein_2Arg(
            string _directory,
            string _filename,
            ref string __result,
            ref bool __state)
        {
            return HandleRequest(
                "BuildAssetLocalCachePathPreinSupported(2)",
                _directory,
                _filename,
                null,
                null,
                null,
                useCombinedSingleArg: false,
                ref __result,
                ref __state);
        }

        private static bool Prefix_Prein_1Arg(
            string _assetName,
            ref string __result,
            ref bool __state)
        {
            return HandleRequest(
                "BuildAssetLocalCachePathPreinSupported(1)",
                null,
                _assetName,
                null,
                null,
                null,
                useCombinedSingleArg: true,
                ref __result,
                ref __state);
        }

        private static void ExitScopeFinalizer(ref bool __state)
        {
            if (__state)
            {
                __state = false;
                if (_reentrancyDepth > 0)
                {
                    _reentrancyDepth--;
                }
            }
        }

        private static bool HandleRequest(
            string overload,
            string? directory,
            string? fileOrAssetName,
            bool? isPrein,
            bool? isAssetNameOnly,
            bool? isSaveForDownload,
            bool useCombinedSingleArg,
            ref string __result,
            ref bool __state)
        {
            __state = false;

            if (_reentrancyDepth > 0)
            {
                return true;
            }

            if (_config == null || !_config.Enabled.Value || _getIndex == null || _normalizer == null || _tracker == null)
            {
                return true;
            }

            try
            {
                if (!AutoTranslatorBridge.IsTranslationActive)
                {
                    TraceIfEnabled(overload, directory, fileOrAssetName, isPrein, isAssetNameOnly, isSaveForDownload, "SKIP", "translation inactive");
                    return EnterOriginal(ref __state);
                }

                if (isSaveForDownload == true)
                {
                    TraceIfEnabled(overload, directory, fileOrAssetName, isPrein, isAssetNameOnly, isSaveForDownload, "SKIP", "isSaveForDownload=true");
                    return EnterOriginal(ref __state);
                }

                if (isAssetNameOnly == true)
                {
                    TraceIfEnabled(overload, directory, fileOrAssetName, isPrein, isAssetNameOnly, isSaveForDownload, "SKIP", "isAssetNameOnly=true");
                    return EnterOriginal(ref __state);
                }

                bool normalizedOk = useCombinedSingleArg
                    ? AssetPathNormalizer.TryNormalize(fileOrAssetName, out AssetLookupKey? key, out string? rejectReason)
                    : AssetPathNormalizer.TryNormalize(directory, fileOrAssetName, out key, out rejectReason);

                if (!normalizedOk || key == null)
                {
                    TraceIfEnabled(overload, directory, fileOrAssetName, isPrein, isAssetNameOnly, isSaveForDownload, "SKIP", rejectReason);
                    return EnterOriginal(ref __state);
                }

                RedirectedResourceIndex index = _getIndex();
                LookupResult lookup = index.Resolve(key, _config.AllowDynamicFileLookup.Value);
                if (!lookup.Found || string.IsNullOrEmpty(lookup.FullPath))
                {
                    TraceIfEnabled(overload, key.Directory, key.FileName, isPrein, isAssetNameOnly, isSaveForDownload, "MISS", null);
                    return EnterOriginal(ref __state);
                }

                if (!File.Exists(lookup.FullPath))
                {
                    _log?.WarnOnce(
                        "stale:" + lookup.FullPath,
                        "Index",
                        "Indexed redirected bundle no longer exists on disk",
                        file: lookup.FullPath,
                        cause: "File was moved or deleted after index scan",
                        action: "Falling back to original game cache path (press Alt+R to refresh index)");
                    TraceIfEnabled(overload, key.Directory, key.FileName, isPrein, isAssetNameOnly, isSaveForDownload, "FALLBACK", "stale indexed file", lookup.FullPath);
                    return EnterOriginal(ref __state);
                }

                BundleNormalizationResult norm = _normalizer.PrepareBundleForLoad(
                    lookup.FullPath,
                    _config.EnablePlatformNormalization.Value);

                if (!norm.IsUsable || string.IsNullOrEmpty(norm.ResolvedPath))
                {
                    _log?.ErrorOnce(
                        "norm:" + lookup.FullPath,
                        "BundleNormalizer",
                        "Bundle normalization failed",
                        file: lookup.FullPath,
                        cause: norm.ErrorCause ?? "Unknown normalization failure",
                        action: "Falling back to original game cache path");
                    TraceIfEnabled(overload, key.Directory, key.FileName, isPrein, isAssetNameOnly, isSaveForDownload, "FALLBACK", norm.ErrorCause, lookup.FullPath);
                    return EnterOriginal(ref __state);
                }

                _tracker.Track(lookup.FullPath);
                _tracker.Track(norm.ResolvedPath);

                if (_config.LogRedirects.Value)
                {
                    _log?.Info(
                        "AssetManagerHook",
                        $"Redirected \"{key.FileName}\" ({lookup.RankTag}, platform={norm.DetectedPlatform?.ToString() ?? "n/a"}, mode={norm.Status})",
                        file: norm.ResolvedPath);
                }

                TraceIfEnabled(
                    overload,
                    key.Directory,
                    key.FileName,
                    isPrein,
                    isAssetNameOnly,
                    isSaveForDownload,
                    $"HIT({lookup.Source}:{lookup.RankTag})",
                    $"platform={norm.DetectedPlatform?.ToString() ?? "n/a"} mode={norm.Status}",
                    norm.ResolvedPath);

                __result = norm.ResolvedPath;
                return false;
            }
            catch (Exception ex)
            {
                _log?.ErrorOnce(
                    $"hook_err:{overload}:{fileOrAssetName}",
                    "AssetManagerHook",
                    $"Unhandled exception in {overload}",
                    file: fileOrAssetName,
                    cause: $"{ex.GetType().Name}: {ex.Message}",
                    action: "Falling back to original game cache path");
                return EnterOriginal(ref __state);
            }
        }

        private static bool EnterOriginal(ref bool state)
        {
            state = true;
            _reentrancyDepth++;
            return true;
        }

        private static void TraceIfEnabled(
            string overload,
            string? directory,
            string? fileName,
            bool? isPrein,
            bool? isAssetNameOnly,
            bool? isSaveForDownload,
            string outcome,
            string? detail,
            string? target = null)
        {
            if (_config == null || !_config.TraceAssetPaths.Value || _traceFormatter == null || _log == null)
            {
                return;
            }

            if (_traceFormatter.MatchesFilter(fileName, target))
            {
                _log.RawInfo(AssetTraceFormatter.FormatAssetManagerTrace(
                    overload,
                    directory,
                    fileName,
                    isPrein,
                    isAssetNameOnly,
                    isSaveForDownload,
                    outcome,
                    detail,
                    target));
            }
        }
    }
}
