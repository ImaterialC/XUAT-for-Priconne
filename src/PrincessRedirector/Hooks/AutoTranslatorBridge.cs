using System;
using System.IO;
using System.Reflection;
using BepInEx;
using HarmonyLib;
using Priconne.Redirector.Core.Diagnostics;
using PrincessRedirector.Configuration;
using PrincessRedirector.Diagnostics;

namespace PrincessRedirector.Hooks
{
    internal static class AutoTranslatorBridge
    {
        private const string AutoTranslationPluginTypeName = "XUnity.AutoTranslator.Plugin.Core.AutoTranslationPlugin";
        private const string AutoTranslatorSettingsTypeName = "XUnity.AutoTranslator.Plugin.Core.AutoTranslatorSettings";

        private static RedirectorConfig? _config;
        private static RedirectorLog? _log;
        private static Action<string>? _onRootOrReload;

        private static object? _pluginInstance;
        private static FieldInfo? _currentField;
        private static FieldInfo? _isInTranslatedModeField;
        private static PropertyInfo? _defaultRedirectedPathProperty;

        public static void Register(
            Harmony harmony,
            RedirectorConfig config,
            RedirectorLog log,
            RedirectorHealthReport report,
            Action<string> onRootOrReload)
        {
            _config = config;
            _log = log;
            _onRootOrReload = onRootOrReload;

            Type? settingsType = AccessTools.TypeByName(AutoTranslatorSettingsTypeName);
            if (settingsType != null)
            {
                _defaultRedirectedPathProperty = settingsType.GetProperty("DefaultRedirectedResourcePath", BindingFlags.Public | BindingFlags.Static);
            }

            Type? pluginType = AccessTools.TypeByName(AutoTranslationPluginTypeName);
            if (pluginType != null)
            {
                _currentField = pluginType.GetField("Current", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
                _isInTranslatedModeField = pluginType.GetField("_isInTranslatedMode", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

                try
                {
                    object? existing = _currentField?.GetValue(null);
                    if (existing != null)
                    {
                        _pluginInstance = existing;
                    }
                }
                catch (Exception)
                {
                    // Ignore early-load read issues
                }
            }

            DefensivePatchRunner.TryPatch(
                harmony,
                report,
                log,
                "AutoTranslatorBridge:Init",
                enabled: true,
                targetTypeName: AutoTranslationPluginTypeName,
                resolveMethod: t => t.GetMethod("Initialize", BindingFlags.Instance | BindingFlags.Public, null, Type.EmptyTypes, null),
                postfix: new HarmonyMethod(typeof(AutoTranslatorBridge), nameof(OnAutoTranslatorInitialized)));

            DefensivePatchRunner.TryPatch(
                harmony,
                report,
                log,
                "AutoTranslatorBridge:Reload",
                enabled: config.ReloadIndexOnXuatReload.Value,
                targetTypeName: AutoTranslationPluginTypeName,
                resolveMethod: t => t.GetMethod("LoadTranslations", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, new[] { typeof(bool) }, null),
                postfix: new HarmonyMethod(typeof(AutoTranslatorBridge), nameof(OnAutoTranslatorReloaded)));
        }

        public static bool IsTranslationActive
        {
            get
            {
                if (_config == null || !_config.RespectTranslationToggle.Value)
                {
                    return true;
                }

                object? instance = _pluginInstance;
                if (instance == null && _currentField != null)
                {
                    try
                    {
                        instance = _currentField.GetValue(null);
                        _pluginInstance = instance;
                    }
                    catch (Exception)
                    {
                        return true;
                    }
                }

                if (instance == null || _isInTranslatedModeField == null)
                {
                    return true;
                }

                try
                {
                    object? value = _isInTranslatedModeField.GetValue(instance);
                    return value is not bool flag || flag;
                }
                catch (Exception)
                {
                    return true;
                }
            }
        }

        public static string ResolveRedirectedResourcesRoot(RedirectorConfig config)
        {
            string? overridePath = config.RedirectedResourcesPathOverride.Value;
            if (!string.IsNullOrWhiteSpace(overridePath))
            {
                return Path.IsPathRooted(overridePath)
                    ? Path.GetFullPath(overridePath)
                    : Path.GetFullPath(Path.Combine(Paths.BepInExRootPath, overridePath));
            }

            if (_defaultRedirectedPathProperty != null)
            {
                try
                {
                    string? xuatPath = _defaultRedirectedPathProperty.GetValue(null) as string;
                    if (!string.IsNullOrWhiteSpace(xuatPath))
                    {
                        return Path.GetFullPath(xuatPath);
                    }
                }
                catch (Exception)
                {
                    // Fall through to default path
                }
            }

            return Path.GetFullPath(Path.Combine(Paths.BepInExRootPath, "Translation", "en", "RedirectedResources"));
        }

        private static void OnAutoTranslatorInitialized(object __instance)
        {
            try
            {
                _pluginInstance = __instance;
                if (_config != null && _onRootOrReload != null)
                {
                    _onRootOrReload("AutoTranslator.Initialize");
                }
            }
            catch (Exception ex)
            {
                _log?.ErrorOnce(
                    "xuat_init",
                    "AutoTranslatorBridge",
                    "Failed refreshing root after AutoTranslator.Initialize",
                    cause: $"{ex.GetType().Name}: {ex.Message}",
                    action: "Keeping existing RedirectedResources root");
            }
        }

        private static void OnAutoTranslatorReloaded(bool reload)
        {
            if (!reload)
            {
                return;
            }

            try
            {
                _onRootOrReload?.Invoke("AutoTranslator.LoadTranslations(reload=true)");
            }
            catch (Exception ex)
            {
                _log?.Error(
                    "AutoTranslatorBridge",
                    "Failed rebuilding RedirectedResources index on Alt+R reload",
                    cause: $"{ex.GetType().Name}: {ex.Message}",
                    action: "Keeping previous IndexSnapshot active");
            }
        }
    }
}
