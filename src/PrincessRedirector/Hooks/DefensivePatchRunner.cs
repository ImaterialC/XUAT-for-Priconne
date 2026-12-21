using System;
using System.Reflection;
using HarmonyLib;
using Priconne.Redirector.Core.Diagnostics;
using PrincessRedirector.Diagnostics;

namespace PrincessRedirector.Hooks
{
    internal static class DefensivePatchRunner
    {
        public static ModuleHookStatus TryPatch(
            Harmony harmony,
            RedirectorHealthReport report,
            RedirectorLog log,
            string moduleName,
            bool enabled,
            string targetTypeName,
            Func<Type, MethodInfo?> resolveMethod,
            HarmonyMethod? prefix = null,
            HarmonyMethod? postfix = null,
            HarmonyMethod? finalizer = null)
        {
            if (!enabled)
            {
                report.AddModule(moduleName, ModuleHookStatus.DISABLED, "disabled in config");
                return ModuleHookStatus.DISABLED;
            }

            Type? targetType;
            try
            {
                targetType = AccessTools.TypeByName(targetTypeName);
            }
            catch (Exception ex)
            {
                string cause = $"{ex.GetType().Name}: {ex.Message}";
                report.AddModule(moduleName, ModuleHookStatus.MISSING_TYPE, cause);
                log.Error(moduleName, $"Failed resolving type \"{targetTypeName}\"", cause: cause, action: "Module skipped");
                return ModuleHookStatus.MISSING_TYPE;
            }

            if (targetType == null)
            {
                report.AddModule(moduleName, ModuleHookStatus.MISSING_TYPE, targetTypeName);
                log.Warn(moduleName, $"Target type \"{targetTypeName}\" not found", cause: "MISSING_TYPE", action: "Module skipped");
                return ModuleHookStatus.MISSING_TYPE;
            }

            MethodInfo? targetMethod;
            try
            {
                targetMethod = resolveMethod(targetType);
            }
            catch (Exception ex)
            {
                string cause = $"{ex.GetType().Name}: {ex.Message}";
                report.AddModule(moduleName, ModuleHookStatus.SIGNATURE_MISMATCH, cause);
                log.Error(moduleName, $"Failed resolving method on \"{targetTypeName}\"", cause: cause, action: "Module skipped");
                return ModuleHookStatus.SIGNATURE_MISMATCH;
            }

            if (targetMethod == null)
            {
                report.AddModule(moduleName, ModuleHookStatus.SIGNATURE_MISMATCH, $"method not found on {targetTypeName}");
                log.Warn(moduleName, $"Target method not found on \"{targetTypeName}\"", cause: "SIGNATURE_MISMATCH", action: "Module skipped");
                return ModuleHookStatus.SIGNATURE_MISMATCH;
            }

            try
            {
                harmony.Patch(targetMethod, prefix: prefix, postfix: postfix, finalizer: finalizer);
                report.AddModule(moduleName, ModuleHookStatus.OK, targetMethod.Name);
                return ModuleHookStatus.OK;
            }
            catch (Exception ex)
            {
                string cause = $"{ex.GetType().Name}: {ex.Message}";
                report.AddModule(moduleName, ModuleHookStatus.PATCH_FAILED, cause);
                log.Error(moduleName, $"Harmony patch failed on \"{targetTypeName}.{targetMethod.Name}\"", cause: cause, action: "Module disabled; other modules continue");
                return ModuleHookStatus.PATCH_FAILED;
            }
        }
    }
}
