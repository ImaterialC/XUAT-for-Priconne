using System;
using System.Collections.Generic;

namespace Priconne.Redirector.Core.PathResolution
{
    public readonly struct FolderRank : IComparable<FolderRank>
    {
        public FolderRank(int priorityIndex, string label, int directoryDepth, string normalizedRelativePath)
        {
            PriorityIndex = priorityIndex;
            Label = label;
            DirectoryDepth = directoryDepth;
            NormalizedRelativePath = normalizedRelativePath;
        }

        public int PriorityIndex { get; }
        public string Label { get; }
        public int DirectoryDepth { get; }
        public string NormalizedRelativePath { get; }

        public string FormatTag()
        {
            return $"rank={PriorityIndex}:{Label}";
        }

        public int CompareTo(FolderRank other)
        {
            int cmp = PriorityIndex.CompareTo(other.PriorityIndex);
            if (cmp != 0)
            {
                return cmp;
            }

            cmp = DirectoryDepth.CompareTo(other.DirectoryDepth);
            if (cmp != 0)
            {
                return cmp;
            }

            return StringComparer.OrdinalIgnoreCase.Compare(NormalizedRelativePath, other.NormalizedRelativePath);
        }
    }

    public sealed class FolderPriorityMatcher
    {
        public const string DefaultPriorityOrder = "., Manual, Global, *, Auto";

        private readonly List<PriorityRule> _rules = new List<PriorityRule>();
        private readonly int _wildcardIndex;
        private readonly string _wildcardLabel;

        public FolderPriorityMatcher(string? priorityOrderCsv)
        {
            string effective = string.IsNullOrWhiteSpace(priorityOrderCsv) ? DefaultPriorityOrder : priorityOrderCsv;
            string[] tokens = effective.Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries);
            int wildcard = -1;

            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < tokens.Length; i++)
            {
                string raw = tokens[i].Trim().Replace('\\', '/').Trim('/');
                if (string.IsNullOrEmpty(raw))
                {
                    raw = ".";
                }

                if (tokens[i].Trim() == ".")
                {
                    raw = ".";
                }

                if (!seen.Add(raw))
                {
                    continue;
                }

                int index = _rules.Count;
                if (raw == "*")
                {
                    wildcard = index;
                    _rules.Add(new PriorityRule(PriorityRuleKind.Wildcard, "*", index));
                }
                else if (raw == ".")
                {
                    _rules.Add(new PriorityRule(PriorityRuleKind.Root, ".", index));
                }
                else
                {
                    _rules.Add(new PriorityRule(PriorityRuleKind.Prefix, raw, index));
                }
            }

            if (wildcard >= 0)
            {
                _wildcardIndex = wildcard;
                _wildcardLabel = "*";
            }
            else
            {
                _wildcardIndex = _rules.Count;
                _wildcardLabel = "unlisted";
            }
        }

        public FolderRank Evaluate(string normalizedRelativePath)
        {
            string rel = (normalizedRelativePath ?? string.Empty).Replace('\\', '/').TrimStart('/');
            int lastSlash = rel.LastIndexOf('/');
            string directory = lastSlash >= 0 ? rel.Substring(0, lastSlash) : string.Empty;
            int depth = string.IsNullOrEmpty(directory) ? 0 : directory.Split('/').Length;

            for (int i = 0; i < _rules.Count; i++)
            {
                PriorityRule rule = _rules[i];
                if (rule.Kind == PriorityRuleKind.Root && string.IsNullOrEmpty(directory))
                {
                    return new FolderRank(rule.Index, ".", depth, rel);
                }

                if (rule.Kind == PriorityRuleKind.Prefix && MatchesPrefix(directory, rule.Token))
                {
                    return new FolderRank(rule.Index, rule.Token, depth, rel);
                }
            }

            return new FolderRank(_wildcardIndex, _wildcardLabel, depth, rel);
        }

        private static bool MatchesPrefix(string directory, string prefix)
        {
            if (string.IsNullOrEmpty(directory))
            {
                return false;
            }

            if (string.Equals(directory, prefix, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            return directory.Length > prefix.Length &&
                   directory.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) &&
                   directory[prefix.Length] == '/';
        }

        private enum PriorityRuleKind
        {
            Root,
            Prefix,
            Wildcard
        }

        private readonly struct PriorityRule
        {
            public PriorityRule(PriorityRuleKind kind, string token, int index)
            {
                Kind = kind;
                Token = token;
                Index = index;
            }

            public PriorityRuleKind Kind { get; }
            public string Token { get; }
            public int Index { get; }
        }
    }
}
