using BepInEx.Configuration;
using Priconne.Redirector.Core.PathResolution;

namespace PrincessRedirector.Configuration
{
    internal sealed class RedirectorConfig
    {
        public RedirectorConfig(ConfigFile config)
        {
            Enabled = config.Bind(
                "Redirection",
                "Enabled",
                true,
                "Master switch for asset bundle redirection.");

            RespectTranslationToggle = config.Bind(
                "Redirection",
                "RespectTranslationToggle",
                true,
                "Disable redirection and skip-dialog resizing when XUAT translation mode is toggled off (Alt+T).");

            RedirectedResourcesPathOverride = config.Bind(
                "Redirection",
                "RedirectedResourcesPathOverride",
                string.Empty,
                "Optional absolute or relative override path for RedirectedResources. Leave empty to follow XUAT AutoTranslatorSettings.DefaultRedirectedResourcePath.");

            EnableRecursiveSubfolderIndex = config.Bind(
                "Redirection",
                "EnableRecursiveSubfolderIndex",
                true,
                "Scan arbitrary source subfolders (e.g. Manual/, Global/, Auto/) recursively while keeping flat root compatibility.");

            FolderPriorityOrder = config.Bind(
                "Redirection",
                "FolderPriorityOrder",
                FolderPriorityMatcher.DefaultPriorityOrder,
                "Comma-separated priority order for duplicate bundle basenames. Use '.' for flat root and '*' for unlisted custom folders.");

            IgnoredFolderNames = config.Bind(
                "Redirection",
                "IgnoredFolderNames",
                "_disabled, _backup",
                "Comma-separated folder names skipped during recursive indexing (dot-prefixed folders are always skipped).");

            AllowDynamicFileLookup = config.Bind(
                "Redirection",
                "AllowDynamicFileLookup",
                true,
                "Allow a single miss-only flat-root File.Exists fallback for newly dropped files.");

            ReloadIndexOnXuatReload = config.Bind(
                "Redirection",
                "ReloadIndexOnXuatReload",
                true,
                "Rebuild the RedirectedResources index automatically when XUAT reloads translations (Alt+R).");

            EnableDeleteProtection = config.Bind(
                "Redirection",
                "EnableDeleteProtection",
                true,
                "Block Cute.AssetManager.DeleteFile attempts targeting RedirectedResources or sidecar cache paths.");

            EnablePlatformNormalization = config.Bind(
                "BundleCompatibility",
                "EnablePlatformNormalization",
                true,
                "Pass Win32/Win64 (TargetPlatform 5/19) through untouched and convert non-Windows bundles (e.g. Android 13) to a sidecar cache.");

            SidecarCacheDirectoryOverride = config.Bind(
                "BundleCompatibility",
                "SidecarCacheDirectoryOverride",
                string.Empty,
                "Optional override directory for converted legacy Android bundles. Defaults to BepInEx/cache/PrincessRedirector.");

            ZeroCrcForRedirectedBundles = config.Bind(
                "BundleCompatibility",
                "ZeroCrcForRedirectedBundles",
                true,
                "Zero Unity AssetBundle LoadFromFile* CRC checks for redirected bundle paths.");

            EnableStorySanitizer = config.Bind(
                "StoryCompat",
                "EnableStorySanitizer",
                true,
                "Preserve legacy Elements.Parser.ConvertBinaryToCommandList argument remaps and escaped-quote sanitation.");

            EnableStorySkipFontSize = config.Bind(
                "StoryCompat",
                "EnableStorySkipFontSize",
                true,
                "Preserve legacy Elements.PartsDialogStorySkip.InitializeParam detail label font resizing while translation is active.");

            StorySkipDetailFontSize = config.Bind(
                "StoryCompat",
                "StorySkipDetailFontSize",
                17,
                "Font size applied to PartsDialogStorySkip.storyDetailLabel when translation mode is active.");

            LogStartupHealthReport = config.Bind(
                "Diagnostics",
                "LogStartupHealthReport",
                true,
                "Emit a structured Startup Health Report showing module hook status and index counts.");

            LogRedirects = config.Bind(
                "Diagnostics",
                "LogRedirects",
                true,
                "Log redirected bundle resolutions.");

            MaxDuplicateWarningsLogged = config.Bind(
                "Diagnostics",
                "MaxDuplicateWarningsLogged",
                50,
                "Maximum number of duplicate bundle warning blocks logged per index scan (0 = unlimited).");

            TraceAssetPaths = config.Bind(
                "Diagnostics",
                "TraceAssetPaths",
                false,
                "Opt-in trace of Cute.AssetManager.BuildAssetLocalCachePath* calls matching TraceFilterRegex.");

            TraceAssetBundleLoads = config.Bind(
                "Diagnostics",
                "TraceAssetBundleLoads",
                false,
                "Opt-in trace of UnityEngine.AssetBundle.LoadFromFile* calls matching TraceFilterRegex.");

            TraceFilterRegex = config.Bind(
                "Diagnostics",
                "TraceFilterRegex",
                "lipsync|storydata",
                "Case-insensitive regex filter for opt-in TraceAssetPaths and TraceAssetBundleLoads logs (empty = log all).");
        }

        public ConfigEntry<bool> Enabled { get; }
        public ConfigEntry<bool> RespectTranslationToggle { get; }
        public ConfigEntry<string> RedirectedResourcesPathOverride { get; }
        public ConfigEntry<bool> EnableRecursiveSubfolderIndex { get; }
        public ConfigEntry<string> FolderPriorityOrder { get; }
        public ConfigEntry<string> IgnoredFolderNames { get; }
        public ConfigEntry<bool> AllowDynamicFileLookup { get; }
        public ConfigEntry<bool> ReloadIndexOnXuatReload { get; }
        public ConfigEntry<bool> EnableDeleteProtection { get; }
        public ConfigEntry<bool> EnablePlatformNormalization { get; }
        public ConfigEntry<string> SidecarCacheDirectoryOverride { get; }
        public ConfigEntry<bool> ZeroCrcForRedirectedBundles { get; }
        public ConfigEntry<bool> EnableStorySanitizer { get; }
        public ConfigEntry<bool> EnableStorySkipFontSize { get; }
        public ConfigEntry<int> StorySkipDetailFontSize { get; }
        public ConfigEntry<bool> LogStartupHealthReport { get; }
        public ConfigEntry<bool> LogRedirects { get; }
        public ConfigEntry<int> MaxDuplicateWarningsLogged { get; }
        public ConfigEntry<bool> TraceAssetPaths { get; }
        public ConfigEntry<bool> TraceAssetBundleLoads { get; }
        public ConfigEntry<string> TraceFilterRegex { get; }
    }
}
