using System.Runtime.InteropServices;
using System.Text.RegularExpressions;

namespace CoreOptimizer.Core.Services;

/// <summary>
/// Queries Windows PDH GPU Engine counters per process ID using locale-independent English counter names.
/// Gracefully returns empty metrics if GPU PDH counters are unavailable.
/// </summary>
public sealed partial class GpuMonitorService : IDisposable
{
    private const uint PDH_FMT_DOUBLE = 0x00000200;
    private const uint PDH_MORE_DATA = 0x800007D2;

    [StructLayout(LayoutKind.Sequential)]
    private struct PDH_FMT_COUNTERVALUE
    {
        public uint CStatus;
        private uint _padding;
        public double doubleValue;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct PDH_FMT_COUNTERVALUE_ITEM_W
    {
        public IntPtr szName;
        public PDH_FMT_COUNTERVALUE FmtValue;
    }

    [DllImport("pdh.dll", CharSet = CharSet.Unicode)]
    private static extern uint PdhOpenQueryW(string? szDataSource, IntPtr dwUserData, out IntPtr phQuery);

    [DllImport("pdh.dll", CharSet = CharSet.Unicode)]
    private static extern uint PdhAddEnglishCounterW(IntPtr hQuery, string szFullCounterPath, IntPtr dwUserData, out IntPtr phCounter);

    [DllImport("pdh.dll")]
    private static extern uint PdhCollectQueryData(IntPtr hQuery);

    [DllImport("pdh.dll", CharSet = CharSet.Unicode)]
    private static extern uint PdhGetFormattedCounterArrayW(
        IntPtr hCounter,
        uint dwFormat,
        ref uint lpdwBufferSize,
        ref uint lpdwItemCount,
        IntPtr itemBuffer);

    [DllImport("pdh.dll")]
    private static extern uint PdhCloseQuery(IntPtr hQuery);

    [GeneratedRegex(@"^pid_(\d+)_(.+)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex InstanceNameRegex();

    private IntPtr _queryHandle;
    private IntPtr _counterHandle;
    private bool _hasPrimedFirstSample;
    private bool _isAvailable;
    private bool _disposed;

    public GpuMonitorService()
    {
        TryInitialize();
    }

    private void TryInitialize()
    {
        try
        {
            if (PdhOpenQueryW(null, IntPtr.Zero, out IntPtr q) != 0)
            {
                return;
            }

            if (PdhAddEnglishCounterW(q, @"\GPU Engine(*)\Utilization Percentage", IntPtr.Zero, out IntPtr c) != 0)
            {
                PdhCloseQuery(q);
                return;
            }

            _queryHandle = q;
            _counterHandle = c;
            _isAvailable = true;

            // Prime initial baseline sample
            if (PdhCollectQueryData(_queryHandle) == 0)
            {
                _hasPrimedFirstSample = true;
            }
        }
        catch
        {
            _isAvailable = false;
        }
    }

    public Dictionary<int, double> SamplePerPidGpuPercent()
    {
        var result = new Dictionary<int, double>();
        if (_disposed || !_isAvailable || _queryHandle == IntPtr.Zero || _counterHandle == IntPtr.Zero)
        {
            return result;
        }

        try
        {
            if (PdhCollectQueryData(_queryHandle) != 0)
            {
                return result;
            }

            if (!_hasPrimedFirstSample)
            {
                _hasPrimedFirstSample = true;
                return result;
            }

            uint bufferSize = 0;
            uint itemCount = 0;
            uint status = PdhGetFormattedCounterArrayW(_counterHandle, PDH_FMT_DOUBLE, ref bufferSize, ref itemCount, IntPtr.Zero);
            if (status != PDH_MORE_DATA || bufferSize == 0 || itemCount == 0)
            {
                return result;
            }

            IntPtr buffer = Marshal.AllocHGlobal((int)bufferSize);
            try
            {
                status = PdhGetFormattedCounterArrayW(_counterHandle, PDH_FMT_DOUBLE, ref bufferSize, ref itemCount, buffer);
                if (status != 0)
                {
                    return result;
                }

                // Task Manager sums across physical adapters/instances per engine type and reports the max engine per PID
                var engineSums = new Dictionary<(int Pid, string EngineType), double>();
                int stride = Marshal.SizeOf<PDH_FMT_COUNTERVALUE_ITEM_W>();
                Regex rx = InstanceNameRegex();

                for (int i = 0; i < (int)itemCount; i++)
                {
                    var item = Marshal.PtrToStructure<PDH_FMT_COUNTERVALUE_ITEM_W>(IntPtr.Add(buffer, i * stride));
                    if (item.FmtValue.CStatus != 0 && item.FmtValue.CStatus != 1)
                    {
                        continue;
                    }

                    double val = item.FmtValue.doubleValue;
                    if (val <= 0.01 || item.szName == IntPtr.Zero)
                    {
                        continue;
                    }

                    string? instanceName = Marshal.PtrToStringUni(item.szName);
                    if (string.IsNullOrEmpty(instanceName))
                    {
                        continue;
                    }

                    Match m = rx.Match(instanceName);
                    if (!m.Success || !int.TryParse(m.Groups[1].Value, out int pid))
                    {
                        continue;
                    }

                    string rest = m.Groups[2].Value;
                    int engIdx = rest.IndexOf("engtype_", StringComparison.OrdinalIgnoreCase);
                    string engineKey = engIdx >= 0 ? rest[engIdx..] : rest;

                    var key = (pid, engineKey);
                    engineSums.TryGetValue(key, out double cur);
                    engineSums[key] = cur + val;
                }

                foreach (var kvp in engineSums)
                {
                    double clamped = Math.Clamp(kvp.Value, 0.0, 100.0);
                    if (!result.TryGetValue(kvp.Key.Pid, out double existing) || clamped > existing)
                    {
                        result[kvp.Key.Pid] = clamped;
                    }
                }
            }
            finally
            {
                Marshal.FreeHGlobal(buffer);
            }
        }
        catch
        {
            // Ignore transient PDH errors safely
        }

        return result;
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        if (_queryHandle != IntPtr.Zero)
        {
            try { PdhCloseQuery(_queryHandle); } catch { /* ignore */ }
            _queryHandle = IntPtr.Zero;
            _counterHandle = IntPtr.Zero;
        }
    }
}
