using System.Runtime.InteropServices;
using CoreOptimizer.Core.Native;

namespace CoreOptimizer.Core.Services;

public sealed record RunningAppSummary(
    string ExecutableName,
    string DisplayName,
    string? ExecutablePath,
    int InstanceCount,
    double CpuPercent,
    double GpuPercent,
    double MemoryMb,
    bool IsSystemProcess,
    int SamplePid);

public sealed class ProcessScannerService : IDisposable
{
    [StructLayout(LayoutKind.Sequential)]
    private struct PROCESS_MEMORY_COUNTERS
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
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool K32GetProcessMemoryInfo(
        IntPtr hProcess,
        out PROCESS_MEMORY_COUNTERS ppsmemCounters,
        uint cb);

    private readonly int _logicalProcessorCount;
    private readonly GpuMonitorService _gpuMonitor = new();
    private readonly Dictionary<int, (string ExeName, string? Path, bool IsSystem)> _metadataCache = new();
    private readonly Dictionary<int, long> _prevCpuTicks = new();
    private readonly Dictionary<string, (double Cpu, double Gpu)> _smoothedExeMetrics = new(StringComparer.OrdinalIgnoreCase);
    private long _prevTimestampTicks = DateTime.UtcNow.Ticks;
    private bool _disposed;

    public ProcessScannerService(int logicalProcessorCount)
    {
        _logicalProcessorCount = Math.Max(1, logicalProcessorCount);
    }

    public List<RunningAppSummary> ScanGroupedApps()
    {
        var snapshots = Win32ProcessApi.EnumerateProcessSnapshots();
        Dictionary<int, double> perPidGpu = _gpuMonitor.SamplePerPidGpuPercent();

        long nowTicks = DateTime.UtcNow.Ticks;
        long elapsedTicks = Math.Max(1, nowTicks - _prevTimestampTicks);
        double totalAvailableTicks = elapsedTicks * (double)_logicalProcessorCount;

        var alivePids = new HashSet<int>(snapshots.Count);
        var grouped = new Dictionary<string, (
            string DisplayName,
            string? ExePath,
            int Count,
            double CpuPercent,
            double GpuPercent,
            double MemoryBytes,
            bool IsSystem,
            int SamplePid)>(StringComparer.OrdinalIgnoreCase);

        foreach (var snap in snapshots)
        {
            alivePids.Add(snap.Pid);
            string exeName = ProcessProtectionList.NormalizeExeName(snap.ExeFile);
            if (string.IsNullOrEmpty(exeName) || ProcessProtectionList.IsProtected(exeName))
            {
                continue;
            }

            if (!_metadataCache.TryGetValue(snap.Pid, out var meta) ||
                !string.Equals(meta.ExeName, exeName, StringComparison.OrdinalIgnoreCase))
            {
                string? path = Win32ProcessApi.TryGetExecutablePath(snap.Pid);
                bool isSys = ProcessProtectionList.IsSystemProcess(exeName, path);
                meta = (exeName, path, isSys);
                _metadataCache[snap.Pid] = meta;
            }

            double cpuPct = 0;
            if (Win32ProcessApi.TryGetProcessTimesTicks(snap.Pid, out long currentTicks))
            {
                if (_prevCpuTicks.TryGetValue(snap.Pid, out long prevTicks) && currentTicks >= prevTicks)
                {
                    cpuPct = ((currentTicks - prevTicks) / totalAvailableTicks) * 100.0;
                }
                _prevCpuTicks[snap.Pid] = currentTicks;
            }

            double gpuPct = perPidGpu.TryGetValue(snap.Pid, out double g) ? g : 0.0;
            ulong memBytes = TryGetWorkingSetBytes(snap.Pid);

            if (grouped.TryGetValue(exeName, out var acc))
            {
                grouped[exeName] = (
                    acc.DisplayName,
                    acc.ExePath ?? meta.Path,
                    acc.Count + 1,
                    acc.CpuPercent + cpuPct,
                    Math.Clamp(acc.GpuPercent + gpuPct, 0.0, 100.0),
                    acc.MemoryBytes + memBytes,
                    acc.IsSystem && meta.IsSystem,
                    acc.SamplePid);
            }
            else
            {
                string displayName = Path.GetFileNameWithoutExtension(exeName);
                grouped[exeName] = (
                    displayName,
                    meta.Path,
                    1,
                    cpuPct,
                    gpuPct,
                    memBytes,
                    meta.IsSystem,
                    snap.Pid);
            }
        }

        // Purge dead PIDs from caches
        foreach (int pid in _metadataCache.Keys.Where(id => !alivePids.Contains(id)).ToList())
        {
            _metadataCache.Remove(pid);
        }
        foreach (int pid in _prevCpuTicks.Keys.Where(id => !alivePids.Contains(id)).ToList())
        {
            _prevCpuTicks.Remove(pid);
        }

        foreach (string exe in _smoothedExeMetrics.Keys.Where(k => !grouped.ContainsKey(k)).ToList())
        {
            _smoothedExeMetrics.Remove(exe);
        }

        _prevTimestampTicks = nowTicks;

        var results = new List<RunningAppSummary>(grouped.Count);
        foreach (var kvp in grouped)
        {
            double rawCpu = Math.Clamp(kvp.Value.CpuPercent, 0.0, 100.0);
            double rawGpu = Math.Clamp(kvp.Value.GpuPercent, 0.0, 100.0);

            double smoothCpu = rawCpu;
            double smoothGpu = rawGpu;
            if (_smoothedExeMetrics.TryGetValue(kvp.Key, out var prev))
            {
                smoothCpu = 0.45 * rawCpu + 0.55 * prev.Cpu;
                smoothGpu = 0.45 * rawGpu + 0.55 * prev.Gpu;
            }
            _smoothedExeMetrics[kvp.Key] = (smoothCpu, smoothGpu);

            results.Add(new RunningAppSummary(
                ExecutableName: kvp.Key,
                DisplayName: kvp.Value.DisplayName,
                ExecutablePath: kvp.Value.ExePath,
                InstanceCount: kvp.Value.Count,
                CpuPercent: smoothCpu,
                GpuPercent: smoothGpu,
                MemoryMb: kvp.Value.MemoryBytes / (1024.0 * 1024.0),
                IsSystemProcess: kvp.Value.IsSystem,
                SamplePid: kvp.Value.SamplePid));
        }

        return results;
    }

    private static ulong TryGetWorkingSetBytes(int pid)
    {
        IntPtr hProcess = Win32ProcessApi.OpenProcess(Win32ProcessApi.PROCESS_QUERY_LIMITED_INFORMATION, false, pid);
        if (hProcess == IntPtr.Zero) return 0;

        try
        {
            var counters = new PROCESS_MEMORY_COUNTERS
            {
                cb = (uint)Marshal.SizeOf<PROCESS_MEMORY_COUNTERS>()
            };
            return K32GetProcessMemoryInfo(hProcess, out counters, counters.cb)
                ? counters.WorkingSetSize.ToUInt64()
                : 0;
        }
        finally
        {
            Win32ProcessApi.CloseHandle(hProcess);
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _gpuMonitor.Dispose();
    }
}
