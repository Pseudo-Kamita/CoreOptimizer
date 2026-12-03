using System.Collections.Concurrent;
using CoreOptimizer.Core.Models;
using CoreOptimizer.Core.Native;

namespace CoreOptimizer.Core.Services;

public readonly record struct RuleRuntimeStatus(
    int RunningCount,
    int AppliedCount,
    int AccessDeniedCount,
    int FailedCount);

public sealed class RuleEngine : IAsyncDisposable
{
    private readonly CpuTopology _topology;
    private readonly object _rulesLock = new();
    private Dictionary<string, ProcessRule> _rulesByExe = new(StringComparer.OrdinalIgnoreCase);
    private int _pollingIntervalMs = 1000;

    private readonly ConcurrentDictionary<int, (string ExeName, ProcessApplyOutcome Outcome)> _pidStates = new();
    private readonly ConcurrentDictionary<string, RuleRuntimeStatus> _ruleStatuses = new(StringComparer.OrdinalIgnoreCase);

    private CancellationTokenSource? _cts;
    private Task? _loopTask;

    public event Action? StatusUpdated;

    public RuleEngine(CpuTopology topology, int pollingIntervalMs = 1000)
    {
        _topology = topology;
        _pollingIntervalMs = Math.Clamp(pollingIntervalMs, 250, 10000);
    }

    public int ActiveRuleCount
    {
        get
        {
            lock (_rulesLock)
            {
                return _rulesByExe.Values.Count(r => r.IsEnabled);
            }
        }
    }

    public void SetPollingInterval(int intervalMs)
    {
        Volatile.Write(ref _pollingIntervalMs, Math.Clamp(intervalMs, 250, 10000));
    }

    public void ReplaceRules(IEnumerable<ProcessRule> rules)
    {
        var next = new Dictionary<string, ProcessRule>(StringComparer.OrdinalIgnoreCase);
        foreach (var rule in rules)
        {
            string exe = ProcessProtectionList.NormalizeExeName(rule.ExecutableName);
            if (!string.IsNullOrEmpty(exe) && !ProcessProtectionList.IsProtected(exe))
            {
                next[exe] = rule.Clone();
            }
        }

        lock (_rulesLock)
        {
            _rulesByExe = next;
        }
    }

    public void Start()
    {
        if (_loopTask is not null) return;

        _cts = new CancellationTokenSource();
        _loopTask = Task.Run(() => RunLoopAsync(_cts.Token));
    }

    public async Task StopAsync()
    {
        if (_cts is null) return;

        try
        {
            _cts.Cancel();
            if (_loopTask is not null)
            {
                await _loopTask.ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException)
        {
            // Expected on shutdown
        }
        finally
        {
            _cts.Dispose();
            _cts = null;
            _loopTask = null;
        }
    }

    public async ValueTask DisposeAsync()
    {
        await StopAsync().ConfigureAwait(false);
    }

    /// <summary>
    /// Immediately enforces a single saved rule across all matching currently running processes.
    /// </summary>
    public RuleRuntimeStatus ApplyRuleNow(ProcessRule rule)
    {
        string exe = ProcessProtectionList.NormalizeExeName(rule.ExecutableName);
        if (string.IsNullOrEmpty(exe) || ProcessProtectionList.IsProtected(exe) || !rule.IsEnabled)
        {
            var empty = new RuleRuntimeStatus(0, 0, 0, 0);
            _ruleStatuses[exe] = empty;
            return empty;
        }

        // Clear cached states for this executable so a newly updated rule is freshly attempted
        foreach (var kvp in _pidStates)
        {
            if (string.Equals(kvp.Value.ExeName, exe, StringComparison.OrdinalIgnoreCase))
            {
                _pidStates.TryRemove(kvp.Key, out _);
            }
        }

        var snapshots = Win32ProcessApi.EnumerateProcessSnapshots();
        int running = 0, applied = 0, denied = 0, failed = 0;

        foreach (var proc in snapshots)
        {
            string snapExe = ProcessProtectionList.NormalizeExeName(proc.ExeFile);
            if (!string.Equals(snapExe, exe, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            running++;
            var outcome = ApplySingleProcess(proc.Pid, rule);
            _pidStates[proc.Pid] = (exe, outcome);

            switch (outcome)
            {
                case ProcessApplyOutcome.Applied:
                case ProcessApplyOutcome.AlreadyCompliant:
                    applied++;
                    break;
                case ProcessApplyOutcome.AccessDenied:
                    denied++;
                    break;
                case ProcessApplyOutcome.Failed:
                    failed++;
                    break;
                case ProcessApplyOutcome.Exited:
                    running = Math.Max(0, running - 1);
                    break;
            }
        }

        var status = new RuleRuntimeStatus(running, applied, denied, failed);
        _ruleStatuses[exe] = status;
        StatusUpdated?.Invoke();
        return status;
    }

    /// <summary>
    /// Restores all currently running instances of an executable back to default scheduling (all cores).
    /// Called when a user disables or deletes a rule.
    /// </summary>
    public void RestoreProcessDefaults(string executableName, bool resetEcoQoS, bool resetPriority)
    {
        string exe = ProcessProtectionList.NormalizeExeName(executableName);
        if (string.IsNullOrEmpty(exe) || ProcessProtectionList.IsProtected(exe))
        {
            return;
        }

        foreach (var kvp in _pidStates)
        {
            if (string.Equals(kvp.Value.ExeName, exe, StringComparison.OrdinalIgnoreCase))
            {
                _pidStates.TryRemove(kvp.Key, out _);
            }
        }

        var snapshots = Win32ProcessApi.EnumerateProcessSnapshots();
        foreach (var proc in snapshots)
        {
            string snapExe = ProcessProtectionList.NormalizeExeName(proc.ExeFile);
            if (!string.Equals(snapExe, exe, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            Win32ProcessApi.RestoreDefaultScheduling(proc.Pid, resetEcoQoS, resetPriority);
        }

        _ruleStatuses.TryRemove(exe, out _);
        StatusUpdated?.Invoke();
    }

    public RuleRuntimeStatus GetRuleRuntimeStatus(string executableName)
    {
        string exe = ProcessProtectionList.NormalizeExeName(executableName);
        return _ruleStatuses.TryGetValue(exe, out var status)
            ? status
            : default;
    }

    public void RunSinglePass()
    {
        Dictionary<string, ProcessRule> snapshotRules;
        lock (_rulesLock)
        {
            if (_rulesByExe.Count == 0 || !_rulesByExe.Values.Any(r => r.IsEnabled))
            {
                _ruleStatuses.Clear();
                _pidStates.Clear();
                return;
            }
            snapshotRules = new Dictionary<string, ProcessRule>(_rulesByExe, StringComparer.OrdinalIgnoreCase);
        }

        var snapshots = Win32ProcessApi.EnumerateProcessSnapshots();
        var alivePids = new HashSet<int>(snapshots.Count);
        var counters = new Dictionary<string, (int Running, int Applied, int Denied, int Failed)>(StringComparer.OrdinalIgnoreCase);

        foreach (var rule in snapshotRules.Values)
        {
            if (rule.IsEnabled)
            {
                counters[rule.ExecutableName] = (0, 0, 0, 0);
            }
        }

        foreach (var proc in snapshots)
        {
            alivePids.Add(proc.Pid);
            string exe = ProcessProtectionList.NormalizeExeName(proc.ExeFile);
            if (string.IsNullOrEmpty(exe) ||
                ProcessProtectionList.IsProtected(exe) ||
                !snapshotRules.TryGetValue(exe, out var rule) ||
                !rule.IsEnabled)
            {
                continue;
            }

            counters.TryGetValue(exe, out var c);
            c.Running++;

            if (_pidStates.TryGetValue(proc.Pid, out var existing) &&
                string.Equals(existing.ExeName, exe, StringComparison.OrdinalIgnoreCase) &&
                existing.Outcome == ProcessApplyOutcome.AccessDenied)
            {
                c.Denied++;
                counters[exe] = c;
                continue;
            }

            var outcome = ApplySingleProcess(proc.Pid, rule);
            _pidStates[proc.Pid] = (exe, outcome);

            switch (outcome)
            {
                case ProcessApplyOutcome.Applied:
                case ProcessApplyOutcome.AlreadyCompliant:
                    c.Applied++;
                    break;
                case ProcessApplyOutcome.AccessDenied:
                    c.Denied++;
                    break;
                case ProcessApplyOutcome.Failed:
                    c.Failed++;
                    break;
                case ProcessApplyOutcome.Exited:
                    c.Running = Math.Max(0, c.Running - 1);
                    break;
            }

            counters[exe] = c;
        }

        foreach (int trackedPid in _pidStates.Keys)
        {
            if (!alivePids.Contains(trackedPid))
            {
                _pidStates.TryRemove(trackedPid, out _);
            }
        }

        foreach (var key in _ruleStatuses.Keys)
        {
            if (!counters.ContainsKey(key))
            {
                _ruleStatuses.TryRemove(key, out _);
            }
        }

        foreach (var kvp in counters)
        {
            _ruleStatuses[kvp.Key] = new RuleRuntimeStatus(
                kvp.Value.Running,
                kvp.Value.Applied,
                kvp.Value.Denied,
                kvp.Value.Failed);
        }

        StatusUpdated?.Invoke();
    }

    private async Task RunLoopAsync(CancellationToken token)
    {
        while (!token.IsCancellationRequested)
        {
            try
            {
                RunSinglePass();
            }
            catch
            {
                // Keep monitoring loop resilient against transient OS process errors
            }

            int delay = Volatile.Read(ref _pollingIntervalMs);
            await Task.Delay(delay, token).ConfigureAwait(false);
        }
    }

    private ProcessApplyOutcome ApplySingleProcess(int pid, ProcessRule rule)
    {
        ProcessApplyOutcome primaryOutcome;

        if (rule.EnforcementMode == EnforcementMode.SoftCpuSets)
        {
            uint[] cpuSetIds = _topology.ResolveCpuSetIds(rule.Preset, rule.CustomMask);
            primaryOutcome = Win32ProcessApi.ApplySoftCpuSets(pid, cpuSetIds, out _);
        }
        else
        {
            ulong mask = _topology.ResolveMask(rule.Preset, rule.CustomMask);
            primaryOutcome = Win32ProcessApi.ApplyHardAffinity(pid, mask, out _);
        }

        if (primaryOutcome is ProcessApplyOutcome.AccessDenied or ProcessApplyOutcome.Exited or ProcessApplyOutcome.Failed)
        {
            return primaryOutcome;
        }

        if (rule.Priority != OptionalPriority.Unchanged)
        {
            Win32ProcessApi.ApplyPriority(pid, rule.Priority, out _);
        }

        if (rule.EnableEcoQoS.HasValue)
        {
            Win32ProcessApi.ApplyEcoQoS(pid, rule.EnableEcoQoS, out _);
        }

        return primaryOutcome;
    }
}
