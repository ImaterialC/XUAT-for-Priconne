using System;
using HarmonyLib;
using Priconne.Redirector.Core.Diagnostics;
using Priconne.Redirector.Core.PathResolution;
using PrincessRedirector.Configuration;
using PrincessRedirector.Diagnostics;

namespace PrincessRedirector.Hooks
{
    internal static class DeleteProtectionHooks
    {
        private static RedirectorLog? _log;
        private static Func<string>? _getRedirectedRoot;
        private static string? _sidecarCacheRoot;

        public static void Register(
            Harmony harmony,
            RedirectorConfig config,
            RedirectorLog log,
            RedirectorHealthReport report,
            Func<string> getRedirectedRoot,
            string sidecarCacheRoot)
        {
            _log = log;
            _getRedirectedRoot = getRedirectedRoot;
            _sidecarCacheRoot = sidecarCacheRoot;

            DefensivePatchRunner.TryPatch(
                harmony,
                report,
                log,
                "DeleteGuard",
                config.EnableDeleteProtection.Value,
                "Cute.AssetManager",
                t => t.GetMethod("DeleteFile", new[] { typeof(string) }),
                prefix: new HarmonyMethod(typeof(DeleteProtectionHooks), nameof(Prefix_DeleteFile)));
        }

        private static bool Prefix_DeleteFile(string _path)
        {
            if (string.IsNullOrWhiteSpace(_path))
            {
                return true;
            }

            try
            {
                string? redirectedRoot = _getRedirectedRoot?.Invoke();
                if (AssetPathNormalizer.IsPathInsideDirectory(_path, redirectedRoot) ||
                    AssetPathNormalizer.IsPathInsideDirectory(_path, _sidecarCacheRoot))
                {
                    _log?.Warn(
                        "DeleteGuard",
                        "Blocked game cache deletion attempt on protected path",
                        file: _path,
                        cause: "Path resides inside RedirectedResources or PrincessRedirector sidecar cache",
                        action: "Suppressed Cute.AssetManager.DeleteFile");
                    return false;
                }
            }
            catch (Exception ex)
            {
                _log?.ErrorOnce(
                    "delete_guard_err",
                    "DeleteGuard",
                    "Error while evaluating delete guard",
                    file: _path,
                    cause: $"{ex.GetType().Name}: {ex.Message}",
                    action: "Allowing original DeleteFile call");
            }

            return true;
        }
    }
}
