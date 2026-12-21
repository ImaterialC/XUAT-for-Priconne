using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace Priconne.Redirector.Core.PathResolution
{
    public sealed class AssetLookupKey
    {
        public AssetLookupKey(string directory, string fileName, string relativePath, bool isHexSha1, bool isHexMd5)
        {
            Directory = directory;
            FileName = fileName;
            RelativePath = relativePath;
            IsHexSha1 = isHexSha1;
            IsHexMd5 = isHexMd5;
        }

        public string Directory { get; }
        public string FileName { get; }
        public string RelativePath { get; }
        public bool IsHexSha1 { get; }
        public bool IsHexMd5 { get; }
    }

    public static class AssetPathNormalizer
    {
        public static bool TryNormalize(string? directory, string? fileName, out AssetLookupKey? key, out string? rejectionReason)
        {
            key = null;
            rejectionReason = null;

            if (string.IsNullOrWhiteSpace(fileName))
            {
                rejectionReason = "Filename is null or empty";
                return false;
            }

            string combined = string.IsNullOrWhiteSpace(directory)
                ? fileName
                : string.Concat(directory, "/", fileName);

            return TryNormalizeCombined(combined, out key, out rejectionReason);
        }

        public static bool TryNormalize(string? assetName, out AssetLookupKey? key, out string? rejectionReason)
        {
            return TryNormalizeCombined(assetName, out key, out rejectionReason);
        }

        private static bool TryNormalizeCombined(string? rawPath, out AssetLookupKey? key, out string? rejectionReason)
        {
            key = null;
            rejectionReason = null;

            if (string.IsNullOrWhiteSpace(rawPath))
            {
                rejectionReason = "Asset path is null or empty";
                return false;
            }

            for (int i = 0; i < rawPath.Length; i++)
            {
                if (char.IsControl(rawPath[i]))
                {
                    rejectionReason = "Asset path contains control characters";
                    return false;
                }
            }

            string trimmed = rawPath.Trim();
            if (trimmed.StartsWith("/", StringComparison.Ordinal) ||
                trimmed.StartsWith("\\", StringComparison.Ordinal) ||
                Path.IsPathRooted(trimmed) ||
                (trimmed.Length >= 2 && char.IsLetter(trimmed[0]) && trimmed[1] == ':'))
            {
                rejectionReason = "Rooted or drive-qualified asset path rejected";
                return false;
            }

            string normalized = trimmed.Replace('\\', '/');
            string[] rawSegments = normalized.Split(new[] { '/' }, StringSplitOptions.RemoveEmptyEntries);
            if (rawSegments.Length == 0)
            {
                rejectionReason = "Asset path has no valid segments";
                return false;
            }

            string[] cleanSegments = new string[rawSegments.Length];
            int cleanCount = 0;

            for (int i = 0; i < rawSegments.Length; i++)
            {
                string seg = rawSegments[i];
                if (seg == ".")
                {
                    continue;
                }

                if (seg == "..")
                {
                    rejectionReason = "Path traversal segment '..' rejected";
                    return false;
                }

                cleanSegments[cleanCount++] = seg;
            }

            if (cleanCount == 0)
            {
                rejectionReason = "Asset path resolved to empty";
                return false;
            }

            string fileName = cleanSegments[cleanCount - 1];
            if (fileName.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
            {
                rejectionReason = "Filename contains invalid characters";
                return false;
            }

            string directory = cleanCount > 1
                ? string.Join("/", cleanSegments, 0, cleanCount - 1)
                : string.Empty;

            string relativePath = cleanCount > 1
                ? string.Concat(directory, "/", fileName)
                : fileName;

            bool isHexSha1 = IsHexString(fileName, 40);
            bool isHexMd5 = IsHexString(fileName, 32);

            key = new AssetLookupKey(directory, fileName, relativePath, isHexSha1, isHexMd5);
            return true;
        }

        public static string ComputeCacheSha1(string fileName)
        {
            if (string.IsNullOrEmpty(fileName))
            {
                return string.Empty;
            }

            byte[] bytes = Encoding.UTF8.GetBytes(fileName);
            using (SHA1 sha1 = SHA1.Create())
            {
                byte[] hash = sha1.ComputeHash(bytes);
                var sb = new StringBuilder(hash.Length * 2);
                for (int i = 0; i < hash.Length; i++)
                {
                    sb.Append(hash[i].ToString("x2"));
                }

                return sb.ToString();
            }
        }

        public static bool IsHexString(string value, int expectedLength)
        {
            if (value == null || value.Length != expectedLength)
            {
                return false;
            }

            for (int i = 0; i < value.Length; i++)
            {
                char c = value[i];
                bool isHex = (c >= '0' && c <= '9') ||
                             (c >= 'a' && c <= 'f') ||
                             (c >= 'A' && c <= 'F');
                if (!isHex)
                {
                    return false;
                }
            }

            return true;
        }

        public static bool IsPathInsideDirectory(string? candidatePath, string? rootDirectory)
        {
            if (string.IsNullOrWhiteSpace(candidatePath) || string.IsNullOrWhiteSpace(rootDirectory))
            {
                return false;
            }

            try
            {
                string fullCandidate = Path.GetFullPath(candidatePath);
                string fullRoot = Path.GetFullPath(rootDirectory).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                string fullRootWithSep = fullRoot + Path.DirectorySeparatorChar;

                return string.Equals(fullCandidate, fullRoot, StringComparison.OrdinalIgnoreCase) ||
                       fullCandidate.StartsWith(fullRootWithSep, StringComparison.OrdinalIgnoreCase);
            }
            catch (Exception)
            {
                return false;
            }
        }
    }
}
