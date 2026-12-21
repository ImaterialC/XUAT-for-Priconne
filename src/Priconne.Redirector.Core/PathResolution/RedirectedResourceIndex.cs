using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Priconne.Redirector.Core.PathResolution
{
    public sealed class IndexedAssetEntry
    {
        public IndexedAssetEntry(string fileName, string relativePath, string fullPath, long fileSize, FolderRank rank, string sha1Hex)
        {
            FileName = fileName;
            RelativePath = relativePath;
            FullPath = fullPath;
            FileSize = fileSize;
            Rank = rank;
            Sha1Hex = sha1Hex;
        }

        public string FileName { get; }
        public string RelativePath { get; }
        public string FullPath { get; }
        public long FileSize { get; }
        public FolderRank Rank { get; }
        public string Sha1Hex { get; }
    }

    public sealed class DuplicateResolution
    {
        public DuplicateResolution(string fileName, IndexedAssetEntry winner, IReadOnlyList<IndexedAssetEntry> ignored)
        {
            FileName = fileName;
            Winner = winner;
            Ignored = ignored;
        }

        public string FileName { get; }
        public IndexedAssetEntry Winner { get; }
        public IReadOnlyList<IndexedAssetEntry> Ignored { get; }
    }

    public sealed class SkippedZeroByteEntry
    {
        public SkippedZeroByteEntry(string relativePath, string fullPath)
        {
            RelativePath = relativePath;
            FullPath = fullPath;
        }

        public string RelativePath { get; }
        public string FullPath { get; }
    }

    public enum LookupSource
    {
        None,
        IndexedBasename,
        IndexedSha1Reverse,
        DynamicFlatRoot
    }

    public readonly struct LookupResult
    {
        public LookupResult(bool found, string? fullPath, string? relativePath, string? rankTag, LookupSource source)
        {
            Found = found;
            FullPath = fullPath;
            RelativePath = relativePath;
            RankTag = rankTag;
            Source = source;
        }

        public bool Found { get; }
        public string? FullPath { get; }
        public string? RelativePath { get; }
        public string? RankTag { get; }
        public LookupSource Source { get; }

        public static LookupResult Miss => new LookupResult(false, null, null, null, LookupSource.None);
    }

    public sealed class RedirectedResourceIndex
    {
        private static readonly HashSet<string> ExcludedExtensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            ".md", ".txt", ".json", ".yaml", ".yml", ".ini", ".cfg", ".log",
            ".bak", ".tmp", ".part", ".ps1", ".py", ".sh", ".bat",
            ".zip", ".7z", ".rar"
        };

        private readonly Dictionary<string, IndexedAssetEntry> _byFileName;
        private readonly Dictionary<string, IndexedAssetEntry> _bySha1;

        public RedirectedResourceIndex(
            string rootDirectory,
            bool recursiveEnabled,
            Dictionary<string, IndexedAssetEntry> byFileName,
            Dictionary<string, IndexedAssetEntry> bySha1,
            IReadOnlyList<DuplicateResolution> duplicates,
            IReadOnlyList<SkippedZeroByteEntry> zeroByteFiles,
            int totalScannedFiles,
            string? scanError)
        {
            RootDirectory = rootDirectory;
            RecursiveEnabled = recursiveEnabled;
            _byFileName = byFileName;
            _bySha1 = bySha1;
            Duplicates = duplicates;
            ZeroByteFiles = zeroByteFiles;
            TotalScannedFiles = totalScannedFiles;
            ScanError = scanError;
        }

        public string RootDirectory { get; }
        public bool RecursiveEnabled { get; }
        public int IndexedCount => _byFileName.Count;
        public int TotalScannedFiles { get; }
        public string? ScanError { get; }
        public IReadOnlyList<DuplicateResolution> Duplicates { get; }
        public IReadOnlyList<SkippedZeroByteEntry> ZeroByteFiles { get; }

        public static RedirectedResourceIndex Build(
            string rootDirectory,
            bool enableRecursiveSubfolderIndex,
            string? folderPriorityOrder,
            string? ignoredFolderNamesCsv)
        {
            var byFileName = new Dictionary<string, IndexedAssetEntry>(StringComparer.OrdinalIgnoreCase);
            var bySha1 = new Dictionary<string, IndexedAssetEntry>(StringComparer.OrdinalIgnoreCase);
            var duplicates = new List<DuplicateResolution>();
            var zeroByteFiles = new List<SkippedZeroByteEntry>();

            if (string.IsNullOrWhiteSpace(rootDirectory))
            {
                return new RedirectedResourceIndex(string.Empty, enableRecursiveSubfolderIndex, byFileName, bySha1, duplicates, zeroByteFiles, 0, "Root directory path is empty");
            }

            string fullRoot;
            try
            {
                fullRoot = Path.GetFullPath(rootDirectory);
            }
            catch (Exception ex)
            {
                return new RedirectedResourceIndex(rootDirectory, enableRecursiveSubfolderIndex, byFileName, bySha1, duplicates, zeroByteFiles, 0, ex.Message);
            }

            if (!Directory.Exists(fullRoot))
            {
                return new RedirectedResourceIndex(fullRoot, enableRecursiveSubfolderIndex, byFileName, bySha1, duplicates, zeroByteFiles, 0, null);
            }

            var priorityMatcher = new FolderPriorityMatcher(folderPriorityOrder);
            var ignoredFolders = ParseIgnoredFolders(ignoredFolderNamesCsv);
            var grouped = new Dictionary<string, List<IndexedAssetEntry>>(StringComparer.OrdinalIgnoreCase);
            int totalScanned = 0;

            try
            {
                var stack = new Stack<string>();
                stack.Push(fullRoot);

                while (stack.Count > 0)
                {
                    string currentDir = stack.Pop();

                    if (enableRecursiveSubfolderIndex)
                    {
                        string[] subDirs;
                        try
                        {
                            subDirs = Directory.GetDirectories(currentDir);
                        }
                        catch (Exception)
                        {
                            continue;
                        }

                        for (int i = 0; i < subDirs.Length; i++)
                        {
                            string dirName = Path.GetFileName(subDirs[i]);
                            if (ShouldSkipDirectory(dirName, ignoredFolders))
                            {
                                continue;
                            }

                            stack.Push(subDirs[i]);
                        }
                    }

                    string[] files;
                    try
                    {
                        files = Directory.GetFiles(currentDir);
                    }
                    catch (Exception)
                    {
                        continue;
                    }

                    for (int i = 0; i < files.Length; i++)
                    {
                        string filePath = files[i];
                        string fileName = Path.GetFileName(filePath);
                        if (string.IsNullOrEmpty(fileName) || fileName.StartsWith(".", StringComparison.Ordinal))
                        {
                            continue;
                        }

                        string ext = Path.GetExtension(fileName);
                        if (!string.IsNullOrEmpty(ext) && ExcludedExtensions.Contains(ext))
                        {
                            continue;
                        }

                        totalScanned++;
                        string relativePath = MakeRelativeForwardPath(fullRoot, filePath);

                        long fileSize;
                        try
                        {
                            fileSize = new FileInfo(filePath).Length;
                        }
                        catch (Exception)
                        {
                            continue;
                        }

                        if (fileSize == 0)
                        {
                            zeroByteFiles.Add(new SkippedZeroByteEntry(relativePath, filePath));
                            continue;
                        }

                        FolderRank rank = priorityMatcher.Evaluate(relativePath);
                        string sha1 = AssetPathNormalizer.ComputeCacheSha1(fileName);
                        var entry = new IndexedAssetEntry(fileName, relativePath, filePath, fileSize, rank, sha1);

                        if (!grouped.TryGetValue(fileName, out List<IndexedAssetEntry>? list))
                        {
                            list = new List<IndexedAssetEntry>(1);
                            grouped[fileName] = list;
                        }

                        list.Add(entry);
                    }
                }
            }
            catch (Exception ex)
            {
                return new RedirectedResourceIndex(fullRoot, enableRecursiveSubfolderIndex, byFileName, bySha1, duplicates, zeroByteFiles, totalScanned, ex.Message);
            }

            foreach (KeyValuePair<string, List<IndexedAssetEntry>> kvp in grouped.OrderBy(p => p.Key, StringComparer.OrdinalIgnoreCase))
            {
                List<IndexedAssetEntry> candidates = kvp.Value;
                if (candidates.Count > 1)
                {
                    candidates.Sort((a, b) => a.Rank.CompareTo(b.Rank));
                    IndexedAssetEntry winner = candidates[0];
                    var ignored = candidates.GetRange(1, candidates.Count - 1);
                    duplicates.Add(new DuplicateResolution(kvp.Key, winner, ignored));
                    byFileName[kvp.Key] = winner;
                    if (!bySha1.ContainsKey(winner.Sha1Hex))
                    {
                        bySha1[winner.Sha1Hex] = winner;
                    }
                }
                else
                {
                    IndexedAssetEntry only = candidates[0];
                    byFileName[kvp.Key] = only;
                    if (!bySha1.ContainsKey(only.Sha1Hex))
                    {
                        bySha1[only.Sha1Hex] = only;
                    }
                }
            }

            return new RedirectedResourceIndex(fullRoot, enableRecursiveSubfolderIndex, byFileName, bySha1, duplicates, zeroByteFiles, totalScanned, null);
        }

        public LookupResult Resolve(AssetLookupKey key, bool allowDynamicFlatRootLookup)
        {
            if (key == null)
            {
                return LookupResult.Miss;
            }

            if (_byFileName.TryGetValue(key.FileName, out IndexedAssetEntry? direct))
            {
                return new LookupResult(true, direct.FullPath, direct.RelativePath, direct.Rank.FormatTag(), LookupSource.IndexedBasename);
            }

            if (key.IsHexSha1 && _bySha1.TryGetValue(key.FileName, out IndexedAssetEntry? shaMatch))
            {
                return new LookupResult(true, shaMatch.FullPath, shaMatch.RelativePath, shaMatch.Rank.FormatTag(), LookupSource.IndexedSha1Reverse);
            }

            if (allowDynamicFlatRootLookup && !string.IsNullOrEmpty(RootDirectory))
            {
                string flatCandidate = Path.Combine(RootDirectory, key.FileName);
                string ext = Path.GetExtension(key.FileName);
                bool excluded = !string.IsNullOrEmpty(ext) && ExcludedExtensions.Contains(ext);
                if (!excluded && File.Exists(flatCandidate))
                {
                    try
                    {
                        if (new FileInfo(flatCandidate).Length > 0)
                        {
                            return new LookupResult(true, flatCandidate, key.FileName, "dynamic:.", LookupSource.DynamicFlatRoot);
                        }
                    }
                    catch (Exception)
                    {
                        return LookupResult.Miss;
                    }
                }
            }

            return LookupResult.Miss;
        }

        public bool TryResolveLogicalNameFromSha1(string? sha1Hex, out string? logicalFileName)
        {
            logicalFileName = null;
            if (string.IsNullOrEmpty(sha1Hex) || !AssetPathNormalizer.IsHexString(sha1Hex, 40))
            {
                return false;
            }

            if (_bySha1.TryGetValue(sha1Hex, out IndexedAssetEntry? entry))
            {
                logicalFileName = entry.FileName;
                return true;
            }

            return false;
        }

        private static HashSet<string> ParseIgnoredFolders(string? csv)
        {
            var result = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (string.IsNullOrWhiteSpace(csv))
            {
                return result;
            }

            string[] parts = csv.Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i < parts.Length; i++)
            {
                string trimmed = parts[i].Trim();
                if (!string.IsNullOrEmpty(trimmed))
                {
                    result.Add(trimmed);
                }
            }

            return result;
        }

        private static bool ShouldSkipDirectory(string dirName, HashSet<string> ignoredFolders)
        {
            if (string.IsNullOrEmpty(dirName) || dirName.StartsWith(".", StringComparison.Ordinal))
            {
                return true;
            }

            return ignoredFolders.Contains(dirName);
        }

        private static string MakeRelativeForwardPath(string rootDir, string fullPath)
        {
            string rootWithSep = rootDir.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
            if (fullPath.StartsWith(rootWithSep, StringComparison.OrdinalIgnoreCase))
            {
                return fullPath.Substring(rootWithSep.Length).Replace('\\', '/');
            }

            return Path.GetFileName(fullPath);
        }
    }
}
