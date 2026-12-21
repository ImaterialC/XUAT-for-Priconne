using System;
using System.IO;
using HarmonyLib;
using Priconne.Redirector.Core.Diagnostics;
using Priconne.Redirector.Core.PathResolution;
using PrincessRedirector.Configuration;
using PrincessRedirector.Diagnostics;
using PrincessRedirector.Runtime;

namespace PrincessRedirector.Hooks
{
    internal static class AssetBundleTraceHooks
    {
        private const string TargetTypeName = "UnityEngine.AssetBundle";

        private static RedirectorConfig? _config;
        private static RedirectorLog? _log;
        private static Func<RedirectedResourceIndex>? _getIndex;
        private static RedirectedPathTracker? _tracker;
        private static AssetTraceFormatter? _traceFormatter;

        public static void Register(
            Harmony harmony,
            RedirectorConfig config,
            RedirectorLog log,
            RedirectorHealthReport report,
            Func<RedirectedResourceIndex> getIndex,
            RedirectedPathTracker tracker,
            AssetTraceFormatter traceFormatter)
        {
            _config = config;
            _log = log;
            _getIndex = getIndex;
            _tracker = tracker;
            _traceFormatter = traceFormatter;

            bool needed = config.TraceAssetBundleLoads.Value || config.ZeroCrcForRedirectedBundles.Value;

            DefensivePatchRunner.TryPatch(
                harmony,
                report,
                log,
                "AssetBundleTrace:Sync",
                needed,
                TargetTypeName,
                t => t.GetMethod("LoadFromFile_Internal", new[] { typeof(string), typeof(uint), typeof(ulong) })
                     ?? t.GetMethod("LoadFromFile", new[] { typeof(string), typeof(uint), typeof(ulong) }),
                prefix: new HarmonyMethod(typeof(AssetBundleTraceHooks), nameof(Prefix_LoadFromFile)));

            DefensivePatchRunner.TryPatch(
                harmony,
                report,
                log,
                "AssetBundleTrace:Async",
                needed,
                TargetTypeName,
                t => t.GetMethod("LoadFromFileAsync_Internal", new[] { typeof(string), typeof(uint), typeof(ulong) })
                     ?? t.GetMethod("LoadFromFileAsync", new[] { typeof(string), typeof(uint), typeof(ulong) }),
                prefix: new HarmonyMethod(typeof(AssetBundleTraceHooks), nameof(Prefix_LoadFromFileAsync)));
        }

        private static void Prefix_LoadFromFile(string path, ref uint crc, ulong offset)
        {
            Inspect("LoadFromFile_Internal", path, ref crc, offset);
        }

        private static void Prefix_LoadFromFileAsync(string path, ref uint crc, ulong offset)
        {
            Inspect("LoadFromFileAsync_Internal", path, ref crc, offset);
        }

        private static void Inspect(string method, string? path, ref uint crc, ulong offset)
        {
            if (_config == null || _tracker == null)
            {
                return;
            }

            try
            {
                bool isRedirected = _tracker.IsTracked(path);
                bool crcZeroed = false;

                if (isRedirected && crc != 0 && _config.ZeroCrcForRedirectedBundles.Value)
                {
                    uint originalCrc = crc;
                    crc = 0;
                    crcZeroed = true;
                    _log?.Info(
                        "AssetBundleTrace",
                        $"Zeroed CRC ({originalCrc} -> 0) for redirected bundle",
                        file: path,
                        action: "Prevented Unity CRC mismatch on swapped bundle");
                }

                if (_config.TraceAssetBundleLoads.Value && _traceFormatter != null && _log != null)
                {
                    string? logicalMatch = null;
                    if (!string.IsNullOrEmpty(path) && _getIndex != null)
                    {
                        string fileName = Path.GetFileName(path);
                        _getIndex().TryResolveLogicalNameFromSha1(fileName, out logicalMatch);
                    }

                    if (_traceFormatter.MatchesFilter(path, logicalMatch))
                    {
                        _log.RawInfo(AssetTraceFormatter.FormatAssetBundleTrace(
                            method,
                            path,
                            logicalMatch,
                            crc,
                            offset,
                            isRedirected,
                            crcZeroed));
                    }
                }
            }
            catch (Exception ex)
            {
                _log?.ErrorOnce(
                    "ab_trace_err",
                    "AssetBundleTrace",
                    "Error inspecting AssetBundle.LoadFromFile*",
                    file: path,
                    cause: $"{ex.GetType().Name}: {ex.Message}",
                    action: "Continuing with original arguments");
            }
        }
    }
}
