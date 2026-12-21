using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using BepInEx;
using BepInEx.Unity.IL2CPP;
using HarmonyLib;
using Priconne.Redirector.Core.Bundles;
using Priconne.Redirector.Core.Diagnostics;
using Priconne.Redirector.Core.PathResolution;
using PrincessRedirector.Configuration;
using PrincessRedirector.Diagnostics;
using PrincessRedirector.Hooks;
using PrincessRedirector.Runtime;

namespace PrincessRedirector
{
    [BepInPlugin(PluginGuid, PluginName, PluginVersion)]
    public sealed class Plugin : BasePlugin
    {
        public const string PluginGuid = "PrincessRedirector";
        public const string PluginName = "PrincessRedirector";
        public const string PluginVersion = "2.0.0";

        private RedirectorConfig? _config;
        private RedirectorLog? _log;
        private Harmony? _harmony;
        private RedirectedResourceIndex _indexSnapshot = RedirectedResourceIndex.Build(string.Empty, true, null, null);
        private string _redirectedRoot = string.Empty;
        private string _sidecarCacheRoot = string.Empty;

        public override void Load()
        {
            _config = new RedirectorConfig(Config);
            _log = new RedirectorLog(Log);
            _harmony = new Harmony(PluginGuid);

            _sidecarCacheRoot = ResolveSidecarCacheDirectory(_config);
            var normalizer = new AssetsToolsBundleNormalizer(_sidecarCacheRoot);
            var tracker = new RedirectedPathTracker();
            var traceFormatter = new AssetTraceFormatter(_config.TraceFilterRegex.Value);

            if (!string.IsNullOrEmpty(traceFormatter.FilterError))
            {
                _log.Warn(
                    "Startup",
                    "Invalid TraceFilterRegex configured; tracing all paths when trace flags are enabled",
                    cause: traceFormatter.FilterError,
                    action: "Check [Diagnostics] TraceFilterRegex in PrincessRedirector.cfg");
            }

            var report = new RedirectorHealthReport(PluginVersion)
            {
                SidecarCacheDirectory = _sidecarCacheRoot
            };

            AutoTranslatorBridge.Register(_harmony, _config, _log, report, RebuildIndex);

            RebuildIndex("Startup");
            report.RedirectedRoot = _redirectedRoot;
            report.Index = _indexSnapshot;

            AssetManagerHooks.Register(
                _harmony,
                _config,
                _log,
                report,
                () => Volatile.Read(ref _indexSnapshot),
                normalizer,
                tracker,
                traceFormatter);

            DeleteProtectionHooks.Register(
                _harmony,
                _config,
                _log,
                report,
                () => Volatile.Read(ref _redirectedRoot),
                _sidecarCacheRoot);

            StorySanitizerHooks.Register(_harmony, _config, _log, report);
            StorySkipFontHooks.Register(_harmony, _config, _log, report);

            AssetBundleTraceHooks.Register(
                _harmony,
                _config,
                _log,
                report,
                () => Volatile.Read(ref _indexSnapshot),
                tracker,
                traceFormatter);

            if (_config.LogStartupHealthReport.Value)
            {
                _log.RawInfo(report.Format());
            }

            if (report.HasFailures)
            {
                _log.Warn(
                    "Startup",
                    "One or more hook modules did not attach cleanly",
                    cause: "See Health Report above for exact module status",
                    action: "Remaining healthy modules remain active");
            }
            else
            {
                _log.Info("Startup", $"PrincessRedirector v{PluginVersion} initialized cleanly");
            }
        }

        private void RebuildIndex(string reason)
        {
            if (_config == null || _log == null)
            {
                return;
            }

            string newRoot = AutoTranslatorBridge.ResolveRedirectedResourcesRoot(_config);
            RedirectedResourceIndex newIndex = RedirectedResourceIndex.Build(
                newRoot,
                _config.EnableRecursiveSubfolderIndex.Value,
                _config.FolderPriorityOrder.Value,
                _config.IgnoredFolderNames.Value);

            Volatile.Write(ref _redirectedRoot, newRoot);
            Volatile.Write(ref _indexSnapshot, newIndex);
            _log.ResetRateLimits();

            if (!string.IsNullOrEmpty(newIndex.ScanError))
            {
                _log.Error(
                    "Index",
                    $"Failed scanning RedirectedResources ({reason})",
                    file: newRoot,
                    cause: newIndex.ScanError,
                    action: "Dynamic flat-root fallback remains available if enabled");
                return;
            }

            _log.Info(
                "Index",
                $"Indexed {newIndex.IndexedCount} active bundle(s) from {newIndex.TotalScannedFiles} file(s) ({reason}, recursive={newIndex.RecursiveEnabled}, duplicates={newIndex.Duplicates.Count}, zeroByteSkipped={newIndex.ZeroByteFiles.Count})",
                file: newRoot);

            for (int i = 0; i < newIndex.ZeroByteFiles.Count; i++)
            {
                SkippedZeroByteEntry skipped = newIndex.ZeroByteFiles[i];
                _log.Warn(
                    "Index",
                    "Skipped empty bundle file during index scan",
                    file: skipped.RelativePath,
                    cause: "File is 0 bytes",
                    action: "Ignored during index scan");
            }

            IReadOnlyList<string> dupWarnings = RedirectorLogFormatter.FormatDuplicateWarnings(
                newIndex.Duplicates,
                _config.MaxDuplicateWarningsLogged.Value);

            for (int i = 0; i < dupWarnings.Count; i++)
            {
                _log.RawWarn(dupWarnings[i]);
            }
        }

        private static string ResolveSidecarCacheDirectory(RedirectorConfig config)
        {
            string? overrideDir = config.SidecarCacheDirectoryOverride.Value;
            if (!string.IsNullOrWhiteSpace(overrideDir))
            {
                return Path.IsPathRooted(overrideDir)
                    ? Path.GetFullPath(overrideDir)
                    : Path.GetFullPath(Path.Combine(Paths.BepInExRootPath, overrideDir));
            }

            return Path.GetFullPath(Path.Combine(Paths.CachePath, PluginGuid));
        }
    }
}
