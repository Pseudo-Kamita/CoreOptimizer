using CoreOptimizer.Core.Native;
using CoreOptimizer.Core.Services;
using Xunit;

namespace CoreOptimizer.Tests;

public sealed class CpuMonitorTests
{
    [Fact]
    public void Sample_CapsRollingHistoryAt45SamplesWithinBounds()
    {
        var topology = CpuTopologyDetector.Detect();
        var monitor = new CpuMonitorService(topology);

        CpuSnapshot? last = null;
        for (int i = 0; i < 50; i++)
        {
            last = monitor.Sample();
        }

        Assert.NotNull(last);
        Assert.Equal(CpuMonitorService.HistoryCapacity, last!.TotalHistory.Count);
        Assert.Equal(45, last.TotalHistory.Count);
        Assert.All(last.TotalHistory, v => Assert.InRange(v, 0.0, 100.0));

        Assert.Equal(topology.TotalLogicalProcessors, last.LogicalMetrics.Count);
        foreach (var metric in last.LogicalMetrics)
        {
            Assert.Equal(45, metric.History.Count);
            Assert.All(metric.History, v => Assert.InRange(v, 0.0, 100.0));
        }
    }

    [Fact]
    public void SetHistoryCapacity_ResetsAndAppliesSelectedWindow()
    {
        Assert.Equal(30, CpuMonitorService.NormalizeHistoryCapacity(30));
        Assert.Equal(45, CpuMonitorService.NormalizeHistoryCapacity(45));
        Assert.Equal(60, CpuMonitorService.NormalizeHistoryCapacity(60));
        Assert.Equal(45, CpuMonitorService.NormalizeHistoryCapacity(0));
        Assert.Equal(45, CpuMonitorService.NormalizeHistoryCapacity(15));
        Assert.Equal(45, CpuMonitorService.NormalizeHistoryCapacity(90));

        var topology = CpuTopologyDetector.Detect();
        var monitor = new CpuMonitorService(topology);
        for (int i = 0; i < 5; i++)
        {
            monitor.Sample();
        }

        monitor.SetHistoryCapacity(30);
        Assert.Equal(30, monitor.CurrentHistoryCapacity);
        CpuSnapshot afterReset30 = monitor.Sample();
        Assert.Single(afterReset30.TotalHistory);

        CpuSnapshot? last30 = null;
        for (int i = 0; i < 35; i++)
        {
            last30 = monitor.Sample();
        }
        Assert.Equal(30, last30!.TotalHistory.Count);
        Assert.All(last30.LogicalMetrics, m => Assert.Equal(30, m.History.Count));

        monitor.SetHistoryCapacity(60);
        Assert.Equal(60, monitor.CurrentHistoryCapacity);
        CpuSnapshot afterReset60 = monitor.Sample();
        Assert.Single(afterReset60.TotalHistory);

        CpuSnapshot? last60 = null;
        for (int i = 0; i < 65; i++)
        {
            last60 = monitor.Sample();
        }
        Assert.Equal(60, last60!.TotalHistory.Count);
        Assert.All(last60.LogicalMetrics, m => Assert.Equal(60, m.History.Count));
    }
}
