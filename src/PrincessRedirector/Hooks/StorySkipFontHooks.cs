using System;
using System.Reflection;
using HarmonyLib;
using Priconne.Redirector.Core.Diagnostics;
using PrincessRedirector.Configuration;
using PrincessRedirector.Diagnostics;

namespace PrincessRedirector.Hooks
{
    internal static class StorySkipFontHooks
    {
        private static RedirectorConfig? _config;
        private static RedirectorLog? _log;
        private static PropertyInfo? _detailLabelProp;
        private static PropertyInfo? _fontSizeProp;

        public static void Register(
            Harmony harmony,
            RedirectorConfig config,
            RedirectorLog log,
            RedirectorHealthReport report)
        {
            _config = config;
            _log = log;

            DefensivePatchRunner.TryPatch(
                harmony,
                report,
                log,
                "StorySkipFont",
                config.EnableStorySkipFontSize.Value,
                "Elements.PartsDialogStorySkip",
                t =>
                {
                    _detailLabelProp = t.GetProperty("storyDetailLabel", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                    _fontSizeProp = _detailLabelProp?.PropertyType.GetProperty("fontSize", BindingFlags.Instance | BindingFlags.Public);
                    return t.GetMethod("InitializeParam", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                },
                prefix: new HarmonyMethod(typeof(StorySkipFontHooks), nameof(Prefix_InitializeParam)));
        }

        private static void Prefix_InitializeParam(object? __instance)
        {
            if (__instance == null || _config == null || !_config.EnableStorySkipFontSize.Value || !AutoTranslatorBridge.IsTranslationActive)
            {
                return;
            }

            if (_detailLabelProp == null || _fontSizeProp == null)
            {
                return;
            }

            try
            {
                object? label = _detailLabelProp.GetValue(__instance);
                if (label == null)
                {
                    return;
                }

                if (label is UnityEngine.Object unityObj && unityObj == null)
                {
                    return;
                }

                _fontSizeProp.SetValue(label, _config.StorySkipDetailFontSize.Value);
            }
            catch (Exception ex)
            {
                _log?.ErrorOnce(
                    "skip_font_runtime",
                    "StorySkipFont",
                    "Failed updating storyDetailLabel.fontSize",
                    cause: $"{ex.GetType().Name}: {ex.Message}",
                    action: "Leaving default font size unchanged");
            }
        }
    }
}
