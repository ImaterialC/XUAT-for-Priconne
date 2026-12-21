using System.Collections.Generic;
using System.Text;
using Priconne.Redirector.Core.PathResolution;

namespace Priconne.Redirector.Core.Diagnostics
{
    public enum ModuleHookStatus
    {
        OK,
        DISABLED,
        MISSING_TYPE,
        SIGNATURE_MISMATCH,
        PATCH_FAILED
    }

    public sealed class ModuleStatusEntry
    {
        public ModuleStatusEntry(string moduleName, ModuleHookStatus status, string? detail = null)
        {
            ModuleName = moduleName;
            Status = status;
            Detail = detail;
        }

        public string ModuleName { get; }
        public ModuleHookStatus Status { get; }
        public string? Detail { get; }
    }

    public sealed class RedirectorHealthReport
    {
        private readonly List<ModuleStatusEntry> _modules = new List<ModuleStatusEntry>();

        public RedirectorHealthReport(string pluginVersion)
        {
            PluginVersion = pluginVersion;
        }

        public string PluginVersion { get; }
        public string? RedirectedRoot { get; set; }
        public string? SidecarCacheDirectory { get; set; }
        public RedirectedResourceIndex? Index { get; set; }
        public IReadOnlyList<ModuleStatusEntry> Modules => _modules;

        public void AddModule(string moduleName, ModuleHookStatus status, string? detail = null)
        {
            _modules.Add(new ModuleStatusEntry(moduleName, status, detail));
        }

        public bool HasFailures
        {
            get
            {
                for (int i = 0; i < _modules.Count; i++)
                {
                    ModuleHookStatus s = _modules[i].Status;
                    if (s == ModuleHookStatus.MISSING_TYPE ||
                        s == ModuleHookStatus.SIGNATURE_MISMATCH ||
                        s == ModuleHookStatus.PATCH_FAILED)
                    {
                        return true;
                    }
                }

                return false;
            }
        }

        public string Format()
        {
            var sb = new StringBuilder();
            string overall = HasFailures ? "DEGRADED" : "OK";
            sb.AppendLine($"[PrincessRedirector:Startup] Health Report v{PluginVersion} (status={overall})");
            sb.AppendLine($"  RedirectedRoot : {RedirectedRoot ?? "<unset>"}");
            sb.AppendLine($"  SidecarCache   : {SidecarCacheDirectory ?? "<unset>"}");

            if (Index != null)
            {
                sb.AppendLine($"  Index          : {Index.IndexedCount} active / {Index.TotalScannedFiles} scanned (recursive={Index.RecursiveEnabled}, duplicates={Index.Duplicates.Count}, zeroByteSkipped={Index.ZeroByteFiles.Count})");
                if (!string.IsNullOrEmpty(Index.ScanError))
                {
                    sb.AppendLine($"  IndexError     : {Index.ScanError}");
                }
            }

            for (int i = 0; i < _modules.Count; i++)
            {
                ModuleStatusEntry m = _modules[i];
                sb.Append("  Module         : ");
                sb.Append(m.ModuleName.PadRight(28));
                sb.Append(" -> ");
                sb.Append(m.Status);
                if (!string.IsNullOrEmpty(m.Detail))
                {
                    sb.Append(" (");
                    sb.Append(m.Detail);
                    sb.Append(')');
                }

                sb.AppendLine();
            }

            return sb.ToString().TrimEnd();
        }
    }
}
