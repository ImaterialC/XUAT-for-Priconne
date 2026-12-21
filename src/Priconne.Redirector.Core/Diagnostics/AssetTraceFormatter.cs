using System;
using System.Text.RegularExpressions;

namespace Priconne.Redirector.Core.Diagnostics
{
    public sealed class AssetTraceFormatter
    {
        private readonly Regex? _filter;

        public AssetTraceFormatter(string? filterRegexPattern)
        {
            if (string.IsNullOrWhiteSpace(filterRegexPattern))
            {
                _filter = null;
                return;
            }

            try
            {
                _filter = new Regex(filterRegexPattern, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(50));
            }
            catch (ArgumentException ex)
            {
                FilterError = ex.Message;
                _filter = null;
            }
        }

        public string? FilterError { get; }

        public bool MatchesFilter(string? value1, string? value2 = null)
        {
            if (_filter == null)
            {
                return true;
            }

            try
            {
                if (!string.IsNullOrEmpty(value1) && _filter.IsMatch(value1))
                {
                    return true;
                }

                if (!string.IsNullOrEmpty(value2) && _filter.IsMatch(value2))
                {
                    return true;
                }
            }
            catch (RegexMatchTimeoutException)
            {
                return false;
            }

            return false;
        }

        public static string FormatAssetManagerTrace(
            string overload,
            string? directory,
            string? fileName,
            bool? prein,
            bool? nameOnly,
            bool? saveForDownload,
            string outcome,
            string? detail = null,
            string? target = null)
        {
            string flags = $"prein={FormatNullableBool(prein)} nameOnly={FormatNullableBool(nameOnly)} saveDl={FormatNullableBool(saveForDownload)}";
            string msg = $"overload={overload} dir=\"{directory ?? string.Empty}\" file=\"{fileName ?? string.Empty}\" {flags} -> {outcome}";
            if (!string.IsNullOrEmpty(detail))
            {
                msg = $"{msg} ({detail})";
            }

            return RedirectorLogFormatter.FormatEvent("AssetManagerHook", msg, file: target);
        }

        public static string FormatAssetBundleTrace(
            string method,
            string? path,
            string? logicalMatch,
            uint crc,
            ulong offset,
            bool isRedirected,
            bool crcZeroed)
        {
            string msg = $"method={method} crc={crc} offset={offset} redirected={isRedirected} crcZeroed={crcZeroed}";
            if (!string.IsNullOrEmpty(logicalMatch))
            {
                msg = $"{msg} logical=\"{logicalMatch}\"";
            }

            return RedirectorLogFormatter.FormatEvent("AssetBundleTrace", msg, file: path);
        }

        private static string FormatNullableBool(bool? value)
        {
            return value.HasValue ? (value.Value ? "true" : "false") : "n/a";
        }
    }
}
