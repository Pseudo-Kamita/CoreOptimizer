using CoreOptimizer.Core.Models;
using CoreOptimizer.Core.Native;

namespace CoreOptimizer.Core.Services;

public sealed record LogicalProcessorMetric(
    LogicalProcessorInfo Info,
    double UtilizationPercent,
    bool IsParked,
    IReadOnlyList<double> History);

public sealed class CpuSnapshot
{
    public required IReadOnlyList<LogicalProcessorMetric> LogicalMetrics { get; init; }
    public double TotalUtilizationPercent { get; init; }
    public double PCoreAveragePercent { get; init; }
    public double ECoreAveragePercent { get; init; }
    public double LpECoreAveragePercent { get; init; }
    public IReadOnlyList<double> CcdAveragePercents { get; init; } = Array.Empty<double>();
    public IReadOnlyList<double> TotalHistory { get; init; } = Array.Empty<double>();
    public IReadOnlyList<double> PCoreHistory { get; init; } = Array.Empty<double>();
    public IReadOnlyList<double> ECoreHistory { get; init; } = Array.Empty<double>();
    public IReadOnlyList<double> Ccd0History { get; init; } = Array.Empty<double>();
    public IReadOnlyList<double> Ccd1History { get; init; } = Array.Empty<double>();
    public int ParkedCount { get; init; }
    public int ActiveCount { get; init; }
}

public sealed class CpuMonitorService
{
    public const int HistoryCapacity = 45;

    private readonly CpuTopology _topology;
    private readonly Queue<double>[] _perCoreHistory;
    private int _historyCapacity;
    private Queue<double> _totalHistory;
    private Queue<double> _pCoreHistory;
    private Queue<double> _eCoreHistory;
    private Queue<double> _ccd0History;
    private Queue<double> _ccd1History;

    private SystemProcessorPerfSample[]? _previousSamples;
    private Dictionary<(ushort Group, int LogicalProcessorIndex), bool> _parkedMap = new();
    private int _sampleCount;

    public CpuMonitorService(CpuTopology topology, int historyCapacity = HistoryCapacity)
    {
        _topology = topology;
        _historyCapacity = NormalizeHistoryCapacity(historyCapacity);
        _perCoreHistory = new Queue<double>[topology.TotalLogicalProcessors];
        for (int i = 0; i < _perCoreHistory.Length; i++)
        {
            _perCoreHistory[i] = new Queue<double>(_historyCapacity);
        }

        _totalHistory = new Queue<double>(_historyCapacity);
        _pCoreHistory = new Queue<double>(_historyCapacity);
        _eCoreHistory = new Queue<double>(_historyCapacity);
        _ccd0History = new Queue<double>(topology.CcdCount >= 2 ? _historyCapacity : 0);
        _ccd1History = new Queue<double>(topology.CcdCount >= 2 ? _historyCapacity : 0);

        foreach (var lp in topology.LogicalProcessors)
        {
            _parkedMap[(lp.Group, lp.LogicalProcessorIndex)] = lp.IsParked;
        }

        // Prime initial baseline sample so the first UI sample shows real values
        _previousSamples = Win32ProcessApi.QueryProcessorPerformance(topology.TotalLogicalProcessors);
    }

    public int CurrentHistoryCapacity => _historyCapacity;

    public static int NormalizeHistoryCapacity(int seconds) => seconds switch
    {
        30 => 30,
        60 => 60,
        _ => HistoryCapacity
    };

    public void SetHistoryCapacity(int seconds)
    {
        _historyCapacity = NormalizeHistoryCapacity(seconds);
        _totalHistory = new Queue<double>(_historyCapacity);
        _pCoreHistory = new Queue<double>(_historyCapacity);
        _eCoreHistory = new Queue<double>(_historyCapacity);
        _ccd0History = new Queue<double>(_topology.CcdCount >= 2 ? _historyCapacity : 0);
        _ccd1History = new Queue<double>(_topology.CcdCount >= 2 ? _historyCapacity : 0);
        for (int i = 0; i < _perCoreHistory.Length; i++)
        {
            _perCoreHistory[i] = new Queue<double>(_historyCapacity);
        }
    }

    public CpuSnapshot Sample()
    {
        int count = _topology.TotalLogicalProcessors;
        var current = Win32ProcessApi.QueryProcessorPerformance(count);
        double[] usages = new double[count];

        if (_previousSamples is not null &&
            _previousSamples.Length == current.Length &&
            current.Length > 0)
        {
            for (int i = 0; i < current.Length; i++)
            {
                long idleDelta = current[i].IdleTime - _previousSamples[i].IdleTime;
                long kernelDelta = current[i].KernelTime - _previousSamples[i].KernelTime;
                long userDelta = current[i].UserTime - _previousSamples[i].UserTime;

                long totalDelta = kernelDelta + userDelta;
                if (totalDelta > 0)
                {
                    // KernelTime includes IdleTime in Windows NtQuerySystemInformation
                    long busyDelta = Math.Max(0, totalDelta - idleDelta);
                    usages[i] = Math.Clamp(100.0 * busyDelta / totalDelta, 0.0, 100.0);
                }
            }
        }

        if (current.Length > 0)
        {
            _previousSamples = current;
        }

        // Refresh live core parking status every 3 ticks to stay ultra-lightweight
        _sampleCount++;
        if (_sampleCount % 3 == 0)
        {
            var rawSets = CpuTopologyDetector.QueryRawCpuSets();
            foreach (var entry in rawSets)
            {
                _parkedMap[(entry.Group, entry.LogicalProcessorIndex)] = entry.IsParked;
            }
        }

        var metrics = new List<LogicalProcessorMetric>(count);
        double totalSum = 0, pSum = 0, eSum = 0, lpESum = 0;
        int pCount = 0, eCount = 0, lpECount = 0, parkedCount = 0;
        double[] ccdSums = _topology.CcdCount > 0 ? new double[_topology.CcdCount] : Array.Empty<double>();
        int[] ccdCounts = _topology.CcdCount > 0 ? new int[_topology.CcdCount] : Array.Empty<int>();

        for (int i = 0; i < count; i++)
        {
            var lp = _topology.LogicalProcessors[i];
            double util = i < usages.Length ? usages[i] : 0.0;
            bool isParked = _parkedMap.TryGetValue((lp.Group, lp.LogicalProcessorIndex), out bool p) ? p : lp.IsParked;
            if (isParked) parkedCount++;

            AppendSample(_perCoreHistory[i], util);
            metrics.Add(new LogicalProcessorMetric(lp, util, isParked, _perCoreHistory[i].ToArray()));
            totalSum += util;

            switch (lp.CoreKind)
            {
                case CoreKind.Performance:
                    pSum += util;
                    pCount++;
                    break;
                case CoreKind.Efficiency:
                    eSum += util;
                    eCount++;
                    break;
                case CoreKind.LowPowerEfficiency:
                    lpESum += util;
                    lpECount++;
                    break;
                case CoreKind.Standard when lp.CcdIndex >= 0 && lp.CcdIndex < ccdSums.Length:
                    ccdSums[lp.CcdIndex] += util;
                    ccdCounts[lp.CcdIndex]++;
                    break;
            }
        }

        double[] ccdAvgs = new double[ccdSums.Length];
        for (int c = 0; c < ccdSums.Length; c++)
        {
            ccdAvgs[c] = ccdCounts[c] > 0 ? ccdSums[c] / ccdCounts[c] : 0;
        }

        double totalAvg = count > 0 ? totalSum / count : 0;
        double pAvg = pCount > 0 ? pSum / pCount : 0;
        double eAvg = eCount > 0 ? eSum / eCount : 0;
        double eCombinedAvg = (eCount + lpECount) > 0
            ? (eSum + lpESum) / (eCount + lpECount)
            : 0;

        AppendSample(_totalHistory, totalAvg);
        AppendSample(_pCoreHistory, pAvg);
        AppendSample(_eCoreHistory, eCombinedAvg);
        if (ccdAvgs.Length >= 2)
        {
            AppendSample(_ccd0History, ccdAvgs[0]);
            AppendSample(_ccd1History, ccdAvgs[1]);
        }

        return new CpuSnapshot
        {
            LogicalMetrics = metrics,
            TotalUtilizationPercent = totalAvg,
            PCoreAveragePercent = pAvg,
            ECoreAveragePercent = eAvg,
            LpECoreAveragePercent = lpECount > 0 ? lpESum / lpECount : 0,
            CcdAveragePercents = ccdAvgs,
            TotalHistory = _totalHistory.ToArray(),
            PCoreHistory = _pCoreHistory.ToArray(),
            ECoreHistory = _eCoreHistory.ToArray(),
            Ccd0History = _ccd0History.ToArray(),
            Ccd1History = _ccd1History.ToArray(),
            ParkedCount = parkedCount,
            ActiveCount = count - parkedCount
        };
    }

    private void AppendSample(Queue<double> queue, double value)
    {
        while (queue.Count >= _historyCapacity)
        {
            queue.Dequeue();
        }
        queue.Enqueue(Math.Clamp(value, 0.0, 100.0));
    }
}
