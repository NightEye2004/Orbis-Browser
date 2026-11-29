using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Web.WebView2.Core;

namespace Orbis.Windows.Services;

/// <summary>WebView2 process enumeration (GetProcessInfos, excludes Crashpad) + memory.</summary>
public static class ProcessProbe
{
    public static async System.Threading.Tasks.Task<string> ReportAsync(CoreWebView2Environment env)
    {
        var infos = env.GetProcessInfos();
        long ws = 0, priv = 0;
        var byKind = new Dictionary<CoreWebView2ProcessKind, int>();
        foreach (var info in infos)
        {
            byKind.TryGetValue(info.Kind, out var c);
            byKind[info.Kind] = c + 1;
            try
            {
                using var p = Process.GetProcessById((int)info.ProcessId);
                if (GetMemory(p.Handle, out var m))
                {
                    ws += (long)m.WorkingSetSize;
                    priv += (long)m.PrivateUsage;
                }
            }
            catch { }
        }
        var sb = new StringBuilder();
        sb.AppendLine($"WebView2 processes: {infos.Count}");
        foreach (var kv in byKind) sb.AppendLine($"  {kv.Key}: {kv.Value}");
        sb.AppendLine($"Working set (sum): {ws / 1024.0 / 1024.0:F1} MB");
        sb.AppendLine($"Private bytes (sum): {priv / 1024.0 / 1024.0:F1} MB");
        return sb.ToString();
    }

    [DllImport("psapi.dll", SetLastError = true)]
    private static extern bool GetProcessMemoryInfo(IntPtr process, out PROCESS_MEMORY_COUNTERS_EX counters, uint size);

    [StructLayout(LayoutKind.Sequential)]
    private struct PROCESS_MEMORY_COUNTERS_EX
    {
        public uint cb;
        public uint PageFaultCount;
        public UIntPtr PeakWorkingSetSize;
        public UIntPtr WorkingSetSize;
        public UIntPtr QuotaPeakPagedPoolUsage;
        public UIntPtr QuotaPagedPoolUsage;
        public UIntPtr QuotaPeakNonPagedPoolUsage;
        public UIntPtr QuotaNonPagedPoolUsage;
        public UIntPtr PagefileUsage;
        public UIntPtr PeakPagefileUsage;
        public UIntPtr PrivateUsage;
    }

    private static bool GetMemory(IntPtr handle, out PROCESS_MEMORY_COUNTERS_EX counters)
    {
        counters = default;
        return GetProcessMemoryInfo(handle, out counters, (uint)Marshal.SizeOf<PROCESS_MEMORY_COUNTERS_EX>());
    }
}