using System;
using System.Collections.Generic;

namespace Priconne.Redirector.Core.Story
{
    public static class StoryCommandSanitizer
    {
        public static bool SanitizeCommand(int commandNumber, int argCount, Func<int, string?> getArg, Action<int, string> setArg)
        {
            if (argCount <= 0 || getArg == null || setArg == null)
            {
                return false;
            }

            bool modified = false;

            for (int i = 0; i < argCount; i++)
            {
                string? value = getArg(i);
                if (value == null)
                {
                    continue;
                }

                if (value == "191511")
                {
                    setArg(i, "118011");
                    modified = true;
                }
                else if (value == "191811")
                {
                    setArg(i, "118111");
                    modified = true;
                }
            }

            if (commandNumber == 1 || commandNumber == 6 || commandNumber == 11 || commandNumber == 32)
            {
                modified |= UnescapeQuotesAt(0, argCount, getArg, setArg);
            }

            if (commandNumber == 6)
            {
                modified |= UnescapeQuotesAt(1, argCount, getArg, setArg);
            }

            return modified;
        }

        public static bool SanitizeCommand(int commandNumber, IList<string?>? args)
        {
            if (args == null || args.Count == 0)
            {
                return false;
            }

            return SanitizeCommand(
                commandNumber,
                args.Count,
                index => args[index],
                (index, value) => args[index] = value);
        }

        private static bool UnescapeQuotesAt(int index, int argCount, Func<int, string?> getArg, Action<int, string> setArg)
        {
            if (index >= argCount)
            {
                return false;
            }

            string? value = getArg(index);
            if (string.IsNullOrEmpty(value) || value.IndexOf("\\\"", StringComparison.Ordinal) < 0)
            {
                return false;
            }

            string sanitized = value.Replace("\\\"", "\"");
            if (sanitized != value)
            {
                setArg(index, sanitized);
                return true;
            }

            return false;
        }
    }
}
