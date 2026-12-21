using System;
using System.Collections.Generic;
using System.Text;
using Priconne.Redirector.Core.PathResolution;

namespace Priconne.Redirector.Core.Diagnostics
{
    public static class RedirectorLogFormatter
    {
        public static string FormatEvent(string module, string message, string? file = null, string? cause = null, string? action = null)
        {
            var sb = new StringBuilder();
            sb.Append("[PrincessRedirector:");
            sb.Append(string.IsNullOrWhiteSpace(module) ? "Core" : module);
            sb.Append("] ");
            sb.Append(message);

            if (!string.IsNullOrEmpty(file))
            {
                sb.Append(" | file=\"");
                sb.Append(file);
                sb.Append('"');
            }

            if (!string.IsNullOrEmpty(cause))
            {
                sb.Append(" | cause=\"");
                sb.Append(cause);
                sb.Append('"');
            }

            if (!string.IsNullOrEmpty(action))
            {
                sb.Append(" | action=\"");
                sb.Append(action);
                sb.Append('"');
            }

            return sb.ToString();
        }

        public static string FormatDuplicateWarning(DuplicateResolution resolution)
        {
            int totalCopies = 1 + resolution.Ignored.Count;
            var sb = new StringBuilder();
            sb.Append(FormatEvent(
                "Index",
                $"Duplicate bundle \"{resolution.FileName}\" detected ({totalCopies} copies)",
                action: "Using highest-priority match and ignoring remaining duplicates"));

            sb.AppendLine();
            sb.Append("  USED    [");
            sb.Append(resolution.Winner.Rank.FormatTag());
            sb.Append("] ");
            sb.Append(resolution.Winner.RelativePath);

            for (int i = 0; i < resolution.Ignored.Count; i++)
            {
                IndexedAssetEntry ignored = resolution.Ignored[i];
                sb.AppendLine();
                sb.Append("  IGNORED [");
                sb.Append(ignored.Rank.FormatTag());
                sb.Append("] ");
                sb.Append(ignored.RelativePath);
            }

            return sb.ToString();
        }

        public static IReadOnlyList<string> FormatDuplicateWarnings(
            IReadOnlyList<DuplicateResolution> duplicates,
            int maxWarningsLogged)
        {
            var output = new List<string>();
            if (duplicates == null || duplicates.Count == 0)
            {
                return output;
            }

            int limit = maxWarningsLogged <= 0
                ? duplicates.Count
                : Math.Min(maxWarningsLogged, duplicates.Count);

            for (int i = 0; i < limit; i++)
            {
                output.Add(FormatDuplicateWarning(duplicates[i]));
            }

            if (limit < duplicates.Count)
            {
                int omitted = duplicates.Count - limit;
                output.Add(FormatEvent(
                    "Index",
                    $"{omitted} additional duplicate bundle warning(s) omitted",
                    cause: $"MaxDuplicateWarningsLogged={maxWarningsLogged}",
                    action: "Set MaxDuplicateWarningsLogged=0 in PrincessRedirector.cfg to print all duplicates"));
            }

            return output;
        }
    }
}
