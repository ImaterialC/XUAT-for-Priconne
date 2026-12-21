using System;
using System.Collections.Concurrent;
using System.IO;

namespace PrincessRedirector.Runtime
{
    internal sealed class RedirectedPathTracker
    {
        private const int MaxTrackedEntries = 4096;

        private readonly ConcurrentDictionary<string, byte> _paths =
            new ConcurrentDictionary<string, byte>(StringComparer.OrdinalIgnoreCase);

        public void Track(string? path)
        {
            if (string.IsNullOrWhiteSpace(path))
            {
                return;
            }

            if (_paths.Count >= MaxTrackedEntries)
            {
                _paths.Clear();
            }

            try
            {
                _paths[Path.GetFullPath(path)] = 0;
            }
            catch (Exception)
            {
                _paths[path] = 0;
            }
        }

        public bool IsTracked(string? path)
        {
            if (string.IsNullOrWhiteSpace(path))
            {
                return false;
            }

            if (_paths.ContainsKey(path))
            {
                return true;
            }

            try
            {
                return _paths.ContainsKey(Path.GetFullPath(path));
            }
            catch (Exception)
            {
                return false;
            }
        }
    }
}
