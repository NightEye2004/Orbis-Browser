using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Web.WebView2.Core;

namespace WebView2HostingPoc.Hosting;

/// <summary>
/// Authoritative WebView2 process enumeration via <see cref="CoreWebView2Environment.GetProcessInfos"/>
/// (excludes Crashpad). Memory is read with GetProcessMemoryInfo: working set
/// (physical, includes shared pages) and private bytes (committed, non-shared).
/// Do NOT sum working sets across processes and call it "memory usage".
/// </summary>
public static class ProcessProbe
{
    public sealed record ProcMem(uint Pid, CoreWebView2ProcessKind Kind, long WorkingSet, long PrivateBytes);

    public static async Task<IReadOnlyList<ProcMem>> CollectAsync(CoreWebView2Environment env)
    {
        var infos = env.GetProcessInfos();
        var list = new List<ProcMem>(infos.Count);
        foreach (var info in infos)
        {
            long ws = 0, priv = 0;
            try
            {
                using var p = Process.GetProcessById((int)info.ProcessId);
                if (GetMemory(p.Handle, out var counters))
                {
                    ws = (long)counters.WorkingSetSize;
                    priv = (long)counters.PrivateUsage;
                }
            }
            catch { /* process may have exited between enumeration and open */ }
            list.Add(new ProcMem(info.ProcessId, info.Kind, ws, priv));
        }
        return list;
    }

    public static string Format(IReadOnlyList<ProcMem> procs)
    {
        long ws = 0, priv = 0;
        var byKind = new Dictionary<CoreWebView2ProcessKind, (int count, long ws, long priv)>();
        foreach (var p in procs)
        {
            ws += p.WorkingSet;
            priv += p.PrivateBytes;
            byKind.TryGetValue(p.Kind, out var agg);
            byKind[p.Kind] = (agg.count + 1, agg.ws + p.WorkingSet, agg.priv + p.PrivateBytes);
        }
        var sb = new System.Text.StringBuilder();
        sb.AppendLine($"WebView2 processes: {procs.Count}  |  Σ working set: {ws / 1024.0 / 1024.0:F1} MB  |  Σ private bytes: {priv / 1024.0 / 1024.0:F1} MB");
        foreach (var kv in byKind)
            sb.AppendLine($"  {kv.Key,-16} count={kv.Value.count,-3} ws={kv.Value.ws / 1024.0 / 1024.0:F1} MB  private={kv.Value.priv / 1024.0 / 1024.0:F1} MB");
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