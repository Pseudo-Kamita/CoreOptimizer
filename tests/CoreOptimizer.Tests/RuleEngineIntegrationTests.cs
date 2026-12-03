using System.Diagnostics;
using CoreOptimizer.Core.Models;
using CoreOptimizer.Core.Native;
using CoreOptimizer.Core.Services;
using Xunit;

namespace CoreOptimizer.Tests;

public sealed class RuleEngineIntegrationTests
{
    [Fact]
    public async Task RuleEngine_EnforcesECoresAndPCoresAndRestoresDefaults()
    {
        CpuTopology topology = CpuTopologyDetector.Detect();
        ulong eMask = topology.ResolveMask(CorePreset.ECoresOnly);
        ulong pMask = topology.ResolveMask(CorePreset.PCoresOnly);
        ulong allMask = topology.AllCoresMask;

        Assert.NotEqual(eMask, pMask);

        // findstr.exe waiting on redirected stdin blocks with 0% CPU and needs no network.
        using var child = Process.Start(new ProcessStartInfo
        {
            FileName = "findstr.exe",
            Arguments = "^$",
            CreateNoWindow = true,
            UseShellExecute = false,
            RedirectStandardInput = true,
            RedirectStandardOutput = true
        });

        Assert.NotNull(child);

        await using var engine = new RuleEngine(topology, 500);

        try
        {
            await Task.Delay(150);
            Assert.False(child!.HasExited);

            var eRule = new ProcessRule
            {
                ExecutableName = "findstr.exe",
                DisplayName = "findstr",
                Preset = CorePreset.ECoresOnly,
                EnforcementMode = EnforcementMode.HardAffinity,
                IsEnabled = true
            };

            engine.ReplaceRules(new[] { eRule });
            RuleRuntimeStatus eStatus = engine.ApplyRuleNow(eRule);

            Assert.True(eStatus.AppliedCount >= 1);
            Assert.True(Win32ProcessApi.TryGetProcessAffinityMask(child.Id, out ulong actualE, out ulong sysMask));
            Assert.Equal(eMask & sysMask, actualE);

            var pRule = new ProcessRule
            {
                ExecutableName = "findstr.exe",
                DisplayName = "findstr",
                Preset = CorePreset.PCoresOnly,
                EnforcementMode = EnforcementMode.HardAffinity,
                IsEnabled = true
            };

            engine.ReplaceRules(new[] { pRule });
            RuleRuntimeStatus pStatus = engine.ApplyRuleNow(pRule);

            Assert.True(pStatus.AppliedCount >= 1);
            Assert.True(Win32ProcessApi.TryGetProcessAffinityMask(child.Id, out ulong actualP, out _));
            Assert.Equal(pMask & sysMask, actualP);

            engine.RestoreProcessDefaults("findstr.exe", resetEcoQoS: false, resetPriority: false);
            Assert.True(Win32ProcessApi.TryGetProcessAffinityMask(child.Id, out ulong actualRestored, out _));
            Assert.Equal(allMask & sysMask, actualRestored);
        }
        finally
        {
            try
            {
                if (!child!.HasExited)
                {
                    child.Kill(entireProcessTree: true);
                    child.WaitForExit(3000);
                }
            }
            catch
            {
                // Ignore cleanup error if process already exited
            }
        }
    }
}
