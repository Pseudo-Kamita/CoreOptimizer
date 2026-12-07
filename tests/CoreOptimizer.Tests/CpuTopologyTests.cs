using CoreOptimizer.Core.Models;
using CoreOptimizer.Core.Native;
using Xunit;

namespace CoreOptimizer.Tests;

public sealed class CpuTopologyTests
{
    private static List<RawCpuSetEntry> Build13700KEntries()
    {
        var list = new List<RawCpuSetEntry>();
        // 8 P-Cores (16 LPs), EfficiencyClass = 1
        for (int c = 0; c < 8; c++)
        {
            byte coreIdx = (byte)(c * 2);
            list.Add(new RawCpuSetEntry((uint)(0x100 + c * 2), 0, (byte)(c * 2), coreIdx, 0, 0, 1, false));
            list.Add(new RawCpuSetEntry((uint)(0x100 + c * 2 + 1), 0, (byte)(c * 2 + 1), coreIdx, 0, 0, 1, true));
        }
        // 8 E-Cores (8 LPs), EfficiencyClass = 0
        for (int c = 0; c < 8; c++)
        {
            byte lp = (byte)(16 + c);
            list.Add(new RawCpuSetEntry((uint)(0x100 + lp), 0, lp, lp, 0, 0, 0, true));
        }
        return list;
    }

    private static List<RawCpuSetEntry> Build13900KEntries()
    {
        var list = new List<RawCpuSetEntry>();
        for (int c = 0; c < 8; c++)
        {
            byte coreIdx = (byte)(c * 2);
            list.Add(new RawCpuSetEntry((uint)(0x100 + c * 2), 0, (byte)(c * 2), coreIdx, 0, 0, 1, false));
            list.Add(new RawCpuSetEntry((uint)(0x100 + c * 2 + 1), 0, (byte)(c * 2 + 1), coreIdx, 0, 0, 1, false));
        }
        for (int c = 0; c < 16; c++)
        {
            byte lp = (byte)(16 + c);
            list.Add(new RawCpuSetEntry((uint)(0x100 + lp), 0, lp, lp, 0, 0, 0, false));
        }
        return list;
    }

    private static List<RawCpuSetEntry> BuildLunarLakeEntries()
    {
        // Intel Core Ultra 7 258V (Lunar Lake): 4P (no HT) + 4E, single LLC
        var list = new List<RawCpuSetEntry>();
        for (byte c = 0; c < 4; c++)
        {
            list.Add(new RawCpuSetEntry((uint)(0x100 + c), 0, c, c, 0, 0, 1, false));
        }
        for (byte c = 4; c < 8; c++)
        {
            list.Add(new RawCpuSetEntry((uint)(0x100 + c), 0, c, c, 0, 0, 0, false));
        }
        return list;
    }

    private static List<RawCpuSetEntry> BuildMeteorLakeEntries()
    {
        // 3-tier Hybrid: 6P (12T, eff=2) + 8E (8T, eff=1) + 2 LP-E (2T, eff=0)
        var list = new List<RawCpuSetEntry>();
        for (int c = 0; c < 6; c++)
        {
            byte coreIdx = (byte)(c * 2);
            list.Add(new RawCpuSetEntry((uint)(0x100 + c * 2), 0, (byte)(c * 2), coreIdx, 0, 0, 2, false));
            list.Add(new RawCpuSetEntry((uint)(0x100 + c * 2 + 1), 0, (byte)(c * 2 + 1), coreIdx, 0, 0, 2, false));
        }
        for (int c = 0; c < 8; c++)
        {
            byte lp = (byte)(12 + c);
            list.Add(new RawCpuSetEntry((uint)(0x100 + lp), 0, lp, lp, 0, 0, 1, false));
        }
        for (int c = 0; c < 2; c++)
        {
            byte lp = (byte)(20 + c);
            list.Add(new RawCpuSetEntry((uint)(0x100 + lp), 0, lp, lp, 1, 0, 0, false));
        }
        return list;
    }

    private static List<RawCpuSetEntry> BuildDualCcdEntries()
    {
        // AMD Ryzen 9 7950X3D: 16C / 32T across 2 CCDs (LLC 0 and LLC 1), single EffClass = 0
        var list = new List<RawCpuSetEntry>();
        for (int c = 0; c < 16; c++)
        {
            byte coreIdx = (byte)(c * 2);
            byte llc = (byte)(c < 8 ? 0 : 1);
            list.Add(new RawCpuSetEntry((uint)(0x100 + c * 2), 0, (byte)(c * 2), coreIdx, llc, 0, 0, false));
            list.Add(new RawCpuSetEntry((uint)(0x100 + c * 2 + 1), 0, (byte)(c * 2 + 1), coreIdx, llc, 0, 0, false));
        }
        return list;
    }

    private static List<RawCpuSetEntry> BuildHomogeneousEntries()
    {
        // Standard 6C / 12T CPU (single EffClass = 0, single LLC = 0)
        var list = new List<RawCpuSetEntry>();
        for (int c = 0; c < 6; c++)
        {
            byte coreIdx = (byte)(c * 2);
            list.Add(new RawCpuSetEntry((uint)(0x100 + c * 2), 0, (byte)(c * 2), coreIdx, 0, 0, 0, false));
            list.Add(new RawCpuSetEntry((uint)(0x100 + c * 2 + 1), 0, (byte)(c * 2 + 1), coreIdx, 0, 0, 0, false));
        }
        return list;
    }

    [Fact]
    public void Analyze_13700K_DetectsHybridWithPCoreSmt()
    {
        var topo = CpuTopologyDetector.Analyze("Intel Core i7-13700K", Build13700KEntries());

        Assert.Equal(CpuArchitectureKind.Hybrid, topo.ArchitectureKind);
        Assert.Equal(24, topo.TotalLogicalProcessors);
        Assert.Equal(8, topo.PCorePhysicalCount);
        Assert.Equal(16, topo.PCoreLogicalCount);
        Assert.Equal(8, topo.ECorePhysicalCount);
        Assert.Equal(8, topo.ECoreLogicalCount);
        Assert.True(topo.HasPCoreSmt);

        Assert.Equal(0x0000FFFFUL, topo.ResolveMask(CorePreset.PCoresOnly));
        Assert.Equal(0x00005555UL, topo.ResolveMask(CorePreset.PCoresPhysicalOnly));
        Assert.Equal(0x00FF0000UL, topo.ResolveMask(CorePreset.ECoresOnly));
        Assert.Equal(0x00FFFFFFUL, topo.ResolveMask(CorePreset.AllCores));

        Assert.Contains(CorePreset.PCoresPhysicalOnly, topo.GetAvailablePresets());
        Assert.Equal("Intel Core i7-13700K  ·  8P (16T) + 8E (8T)", topo.FormatHeaderSummary());
    }

    [Fact]
    public void Analyze_13900K_Detects32ThreadsCorrectly()
    {
        var topo = CpuTopologyDetector.Analyze("Intel Core i9-13900K", Build13900KEntries());

        Assert.Equal(CpuArchitectureKind.Hybrid, topo.ArchitectureKind);
        Assert.Equal(32, topo.TotalLogicalProcessors);
        Assert.Equal(8, topo.PCorePhysicalCount);
        Assert.Equal(16, topo.PCoreLogicalCount);
        Assert.Equal(16, topo.ECorePhysicalCount);
        Assert.Equal(16, topo.ECoreLogicalCount);
        Assert.Equal(0x0000FFFFUL, topo.ResolveMask(CorePreset.PCoresOnly));
        Assert.Equal(0xFFFF0000UL, topo.ResolveMask(CorePreset.ECoresOnly));
        Assert.Equal(0xFFFFFFFFUL, topo.ResolveMask(CorePreset.AllCores));
    }

    [Fact]
    public void Analyze_LunarLake_DetectsHybridWithoutSmt()
    {
        var topo = CpuTopologyDetector.Analyze("Intel Core Ultra 7 258V", BuildLunarLakeEntries());

        Assert.Equal(CpuArchitectureKind.Hybrid, topo.ArchitectureKind);
        Assert.Equal(8, topo.TotalLogicalProcessors);
        Assert.Equal(4, topo.PCorePhysicalCount);
        Assert.Equal(4, topo.PCoreLogicalCount);
        Assert.Equal(4, topo.ECorePhysicalCount);
        Assert.Equal(4, topo.ECoreLogicalCount);
        Assert.False(topo.HasPCoreSmt);
        Assert.False(topo.HasAnySmt);

        Assert.Equal(0x0FUL, topo.ResolveMask(CorePreset.PCoresOnly));
        Assert.Equal(0xF0UL, topo.ResolveMask(CorePreset.ECoresOnly));
        Assert.DoesNotContain(CorePreset.PCoresPhysicalOnly, topo.GetAvailablePresets());
        Assert.Equal("Intel Core Ultra 7 258V  ·  4P (4T) + 4E (4T)", topo.FormatHeaderSummary());
    }

    [Fact]
    public void Analyze_MeteorLake_DetectsThreeEfficiencyTiers()
    {
        var topo = CpuTopologyDetector.Analyze("Intel Core Ultra 7 155H", BuildMeteorLakeEntries());

        Assert.Equal(CpuArchitectureKind.Hybrid, topo.ArchitectureKind);
        Assert.Equal(22, topo.TotalLogicalProcessors);
        Assert.Equal(6, topo.PCorePhysicalCount);
        Assert.Equal(12, topo.PCoreLogicalCount);
        Assert.Equal(8, topo.ECorePhysicalCount);
        Assert.Equal(2, topo.LpECorePhysicalCount);
        Assert.True(topo.HasLpECores);

        ulong lpEMask = topo.ResolveMask(CorePreset.LpECoresOnly);
        Assert.Equal(2, CpuTopology.PopCount(lpEMask));
        Assert.Equal(10, CpuTopology.PopCount(topo.ResolveMask(CorePreset.ECoresOnly)));
        Assert.Contains(CorePreset.LpECoresOnly, topo.GetAvailablePresets());
        Assert.Equal("Intel Core Ultra 7 155H  ·  6P (12T) + 8E (8T) + 2 LP-E (2T)", topo.FormatHeaderSummary());
    }

    [Fact]
    public void Analyze_AmdDualCcd_DetectsMultiCcd()
    {
        var topo = CpuTopologyDetector.Analyze("AMD Ryzen 9 7950X3D", BuildDualCcdEntries());

        Assert.Equal(CpuArchitectureKind.MultiCcd, topo.ArchitectureKind);
        Assert.Equal(CpuVendor.Amd, topo.Vendor);
        Assert.Equal(2, topo.CcdCount);
        Assert.Equal(0x0000FFFFUL, topo.ResolveMask(CorePreset.Ccd0Only));
        Assert.Equal(0xFFFF0000UL, topo.ResolveMask(CorePreset.Ccd1Only));
        Assert.Contains(CorePreset.Ccd0Only, topo.GetAvailablePresets());
        Assert.Contains(CorePreset.Ccd1Only, topo.GetAvailablePresets());
        Assert.Equal("AMD Ryzen 9 7950X3D  ·  2 CCDs (16C / 32T)", topo.FormatHeaderSummary());
        Assert.Equal("CCD0·C0", topo.LogicalProcessors[0].ShortTag);
        Assert.Equal("CCD0·C0-SMT", topo.LogicalProcessors[1].ShortTag);
    }

    [Fact]
    public void Analyze_HomogeneousCpu_FlagsNonHybrid()
    {
        var topo = CpuTopologyDetector.Analyze("Intel Core i5-10400", BuildHomogeneousEntries());

        Assert.Equal(CpuArchitectureKind.Homogeneous, topo.ArchitectureKind);
        Assert.Equal(6, topo.TotalPhysicalCores);
        Assert.Equal(12, topo.TotalLogicalProcessors);
        var presets = topo.GetAvailablePresets();
        Assert.DoesNotContain(CorePreset.PCoresOnly, presets);
        Assert.DoesNotContain(CorePreset.ECoresOnly, presets);
        Assert.Contains(CorePreset.PhysicalOnly, presets);
        Assert.Contains(CorePreset.AllCores, presets);
        Assert.Equal("Intel Core i5-10400  ·  6C / 12T", topo.FormatHeaderSummary());
    }

    [Fact]
    public void Detect_LiveHostMachine_ReturnsValidTopology()
    {
        var live = CpuTopologyDetector.Detect();

        Assert.False(string.IsNullOrWhiteSpace(live.CpuName));
        Assert.True(live.TotalLogicalProcessors >= 1);
        Assert.Equal(live.TotalLogicalProcessors, live.LogicalProcessors.Count);
        Assert.InRange(live.TotalPhysicalCores, 1, live.TotalLogicalProcessors);
        Assert.NotEqual(0UL, live.AllCoresMask);
        Assert.Contains(CorePreset.AllCores, live.GetAvailablePresets());

        if (live.ArchitectureKind == CpuArchitectureKind.Hybrid)
        {
            Assert.True(live.PCoreLogicalCount > 0);
            Assert.True(live.ECoreLogicalCount + live.LpECorePhysicalCount > 0);
            CorePreset secondTierPreset = live.HasECores ? CorePreset.ECoresOnly : CorePreset.LpECoresOnly;
            Assert.NotEqual(
                live.ResolveMask(CorePreset.PCoresOnly),
                live.ResolveMask(secondTierPreset));
        }
    }

    [Fact]
    public void Analyze_PantherLake_DetectsThreeTiersWhenEAndLpEShareEfficiencyClass()
    {
        // Panther Lake (e.g., 4P no-HT eff=1 llc=0 + 8E eff=0 llc=0 + 4 SoC LP-E eff=0 llc=1)
        var entries = new List<RawCpuSetEntry>();
        for (byte c = 0; c < 4; c++)
        {
            entries.Add(new RawCpuSetEntry((uint)(0x100 + c), 0, c, c, 0, 0, 1, false));
        }
        for (byte c = 4; c < 12; c++)
        {
            entries.Add(new RawCpuSetEntry((uint)(0x100 + c), 0, c, c, 0, 0, 0, false));
        }
        for (byte c = 12; c < 16; c++)
        {
            entries.Add(new RawCpuSetEntry((uint)(0x100 + c), 0, c, c, 1, 0, 0, false));
        }

        var topo = CpuTopologyDetector.Analyze("Intel Core Ultra Panther Lake", entries);

        Assert.Equal(CpuArchitectureKind.Hybrid, topo.ArchitectureKind);
        Assert.Equal(CpuVendor.Intel, topo.Vendor);
        Assert.Equal(4, topo.PCorePhysicalCount);
        Assert.Equal(4, topo.PCoreLogicalCount);
        Assert.Equal(8, topo.ECorePhysicalCount);
        Assert.Equal(8, topo.ECoreLogicalCount);
        Assert.Equal(4, topo.LpECorePhysicalCount);
        Assert.Equal(4, topo.LpECoreLogicalCount);
        Assert.False(topo.HasPCoreSmt);
        Assert.True(topo.HasLpECores);

        ulong pMask = topo.ResolveMask(CorePreset.PCoresOnly);
        ulong eMask = topo.ResolveMask(CorePreset.ECoresOnly);
        ulong lpEMask = topo.ResolveMask(CorePreset.LpECoresOnly);

        Assert.Equal(0x000FUL, pMask);
        Assert.Equal(0xFFF0UL, eMask);
        Assert.Equal(0xF000UL, lpEMask);
        Assert.DoesNotContain(CorePreset.PCoresPhysicalOnly, topo.GetAvailablePresets());
        Assert.Contains(CorePreset.LpECoresOnly, topo.GetAvailablePresets());
        Assert.Equal("Intel Core Ultra Panther Lake  ·  4P (4T) + 8E (8T) + 4 LP-E (4T)", topo.FormatHeaderSummary());
    }

    [Fact]
    public void Analyze_LunarLake_SeparateLlc_DetectsPAndLpECoresWithoutEmptyETier()
    {
        // Lunar Lake 258V: 4P (eff=1, llc=0) + 4 LP-E on separate LLC/island (eff=0, llc=1), no compute E-cores
        var entries = new List<RawCpuSetEntry>();
        for (byte c = 0; c < 4; c++)
        {
            entries.Add(new RawCpuSetEntry((uint)(0x100 + c), 0, c, c, 0, 0, 1, false));
        }
        for (byte c = 4; c < 8; c++)
        {
            entries.Add(new RawCpuSetEntry((uint)(0x100 + c), 0, c, c, 1, 0, 0, false));
        }

        var topo = CpuTopologyDetector.Analyze("Intel Core Ultra 7 258V", entries);

        Assert.Equal(CpuArchitectureKind.Hybrid, topo.ArchitectureKind);
        Assert.Equal(CpuVendor.Intel, topo.Vendor);
        Assert.Equal(4, topo.PCorePhysicalCount);
        Assert.Equal(4, topo.PCoreLogicalCount);
        Assert.Equal(0, topo.ECorePhysicalCount);
        Assert.Equal(0, topo.ECoreLogicalCount);
        Assert.Equal(4, topo.LpECorePhysicalCount);
        Assert.Equal(4, topo.LpECoreLogicalCount);
        Assert.False(topo.HasECores);
        Assert.True(topo.HasLpECores);
        Assert.Equal("Intel Core Ultra 7 258V  ·  4P (4T) + 4 LP-E (4T)", topo.FormatHeaderSummary());

        var presets = topo.GetAvailablePresets();
        Assert.Contains(CorePreset.LpECoresOnly, presets);
        Assert.DoesNotContain(CorePreset.ECoresOnly, presets);

        // Existing saved ECoresOnly rules keep resolving to the LP-E bitmask for backward compatibility.
        Assert.Equal(0xF0UL, topo.ResolveMask(CorePreset.LpECoresOnly));
        Assert.Equal(0xF0UL, topo.ResolveMask(CorePreset.ECoresOnly));
    }

    [Fact]
    public void Analyze_UnknownVendorHybrid_UsesTaskManagerStyleTotalFallback()
    {
        var entries = new List<RawCpuSetEntry>();
        for (byte c = 0; c < 4; c++)
        {
            entries.Add(new RawCpuSetEntry((uint)(0x100 + c), 0, c, c, 0, 0, 1, false));
        }
        for (byte c = 4; c < 8; c++)
        {
            entries.Add(new RawCpuSetEntry((uint)(0x100 + c), 0, c, c, 1, 0, 0, false));
        }

        var topo = CpuTopologyDetector.Analyze("Custom Heterogeneous SoC", entries);

        Assert.Equal(CpuArchitectureKind.Hybrid, topo.ArchitectureKind);
        Assert.Equal(CpuVendor.Unknown, topo.Vendor);
        Assert.Equal("Custom Heterogeneous SoC  ·  8C / 8T", topo.FormatHeaderSummary());
    }

    [Fact]
    public void Analyze_IntelBogusPerCoreLlc_DoesNotMisclassifyECoresAsLpE()
    {
        // Guard: if VM/firmware assigns a distinct LLC index per physical core, don't classify E-cores as LP-E.
        var entries = new List<RawCpuSetEntry>();
        for (byte c = 0; c < 4; c++)
        {
            entries.Add(new RawCpuSetEntry((uint)(0x100 + c), 0, c, c, c, 0, 1, false));
        }
        for (byte c = 4; c < 8; c++)
        {
            entries.Add(new RawCpuSetEntry((uint)(0x100 + c), 0, c, c, c, 0, 0, false));
        }

        var topo = CpuTopologyDetector.Analyze("Intel Core Ultra Custom", entries);

        Assert.Equal(CpuArchitectureKind.Hybrid, topo.ArchitectureKind);
        Assert.Equal(4, topo.PCorePhysicalCount);
        Assert.Equal(4, topo.ECorePhysicalCount);
        Assert.Equal(0, topo.LpECorePhysicalCount);
        Assert.False(topo.HasLpECores);
    }

    [Fact]
    public void Analyze_AmdStrixPoint_EfficiencyClassWithSeparateLlc_DetectsZenAndZenC()
    {
        // AMD Ryzen AI 9 HX 370 (Strix Point): 4 Zen 5 cores (8T, eff=1, llc=0) + 8 Zen 5c cores (16T, eff=0, llc=1)
        var entries = new List<RawCpuSetEntry>();
        for (int c = 0; c < 4; c++)
        {
            byte coreIdx = (byte)(c * 2);
            entries.Add(new RawCpuSetEntry((uint)(0x100 + c * 2), 0, (byte)(c * 2), coreIdx, 0, 0, 1, false));
            entries.Add(new RawCpuSetEntry((uint)(0x100 + c * 2 + 1), 0, (byte)(c * 2 + 1), coreIdx, 0, 0, 1, false));
        }
        for (int c = 4; c < 12; c++)
        {
            byte coreIdx = (byte)(c * 2);
            entries.Add(new RawCpuSetEntry((uint)(0x100 + c * 2), 0, (byte)(c * 2), coreIdx, 1, 0, 0, false));
            entries.Add(new RawCpuSetEntry((uint)(0x100 + c * 2 + 1), 0, (byte)(c * 2 + 1), coreIdx, 1, 0, 0, false));
        }

        var topo = CpuTopologyDetector.Analyze("AMD Ryzen AI 9 HX 370", entries);

        Assert.Equal(CpuArchitectureKind.Hybrid, topo.ArchitectureKind);
        Assert.Equal(CpuVendor.Amd, topo.Vendor);
        Assert.True(topo.IsAmdHybrid);
        Assert.Equal(4, topo.PCorePhysicalCount);
        Assert.Equal(8, topo.PCoreLogicalCount);
        Assert.Equal(8, topo.ECorePhysicalCount);
        Assert.Equal(16, topo.ECoreLogicalCount);
        Assert.Equal(0, topo.LpECorePhysicalCount);
        Assert.False(topo.HasLpECores);
        Assert.True(topo.HasPCoreSmt);
        Assert.Equal("AMD Ryzen AI 9 HX 370  ·  4 Zen (8T) + 8 Zen c (16T)", topo.FormatHeaderSummary());
        Assert.Equal("Zen0", topo.LogicalProcessors[0].ShortTag);
        Assert.Equal("Zen0-SMT", topo.LogicalProcessors[1].ShortTag);
        Assert.Equal("Zenc0", topo.LogicalProcessors[8].ShortTag);
        Assert.Equal("Zenc0-SMT", topo.LogicalProcessors[9].ShortTag);
    }

    [Fact]
    public void Analyze_AmdPhoenix2_CpuidCoreTypeFallback_DetectsZenAndZenC()
    {
        // AMD Ryzen 5 7545U (Phoenix 2): uniform EfficiencyClass=0, single LLC=0, CPUID 0x80000026 CoreType 0 (2 Zen / 4T) + 1 (4 Zen c / 8T)
        var entries = new List<RawCpuSetEntry>();
        for (int c = 0; c < 6; c++)
        {
            byte coreIdx = (byte)(c * 2);
            byte coreType = (byte)(c < 2 ? 0 : 1);
            entries.Add(new RawCpuSetEntry((uint)(0x100 + c * 2), 0, (byte)(c * 2), coreIdx, 0, 0, 0, false, coreType));
            entries.Add(new RawCpuSetEntry((uint)(0x100 + c * 2 + 1), 0, (byte)(c * 2 + 1), coreIdx, 0, 0, 0, false, coreType));
        }

        var topo = CpuTopologyDetector.Analyze("AMD Ryzen 5 7545U", entries);

        Assert.Equal(CpuArchitectureKind.Hybrid, topo.ArchitectureKind);
        Assert.Equal(CpuVendor.Amd, topo.Vendor);
        Assert.True(topo.IsAmdHybrid);
        Assert.Equal(2, topo.PCorePhysicalCount);
        Assert.Equal(4, topo.PCoreLogicalCount);
        Assert.Equal(4, topo.ECorePhysicalCount);
        Assert.Equal(8, topo.ECoreLogicalCount);
        Assert.True(topo.HasPCoreSmt);
        Assert.Equal("AMD Ryzen 5 7545U  ·  2 Zen (4T) + 4 Zen c (8T)", topo.FormatHeaderSummary());
        Assert.Equal(0x00FUL, topo.ResolveMask(CorePreset.PCoresOnly));
        Assert.Equal(0xFF0UL, topo.ResolveMask(CorePreset.ECoresOnly));
    }

    [Fact]
    public void Analyze_AmdDualCcd_UniformCpuidCoreType0_StaysMultiCcd()
    {
        var entries = BuildDualCcdEntries()
            .Select(e => e with { HardwareCoreType = (byte)0 })
            .ToList();

        var topo = CpuTopologyDetector.Analyze("AMD Ryzen 9 7950X3D", entries);

        Assert.Equal(CpuArchitectureKind.MultiCcd, topo.ArchitectureKind);
        Assert.Equal(CpuVendor.Amd, topo.Vendor);
        Assert.Equal(2, topo.CcdCount);
        Assert.Equal("AMD Ryzen 9 7950X3D  ·  2 CCDs (16C / 32T)", topo.FormatHeaderSummary());
        Assert.Equal("CCD0·C0", topo.LogicalProcessors[0].ShortTag);
        Assert.Equal("CCD0·C0-SMT", topo.LogicalProcessors[1].ShortTag);
    }

    [Fact]
    public void Analyze_Amd9950X3D_NonContiguousLlcIndices_DetectsDualCcdAndCpuSets()
    {
        // Windows often reports LastLevelCacheIndex = 0 for CCD0 (LPs 0..15) and 16 for CCD1 (LPs 16..31)
        var entries = new List<RawCpuSetEntry>();
        for (int c = 0; c < 16; c++)
        {
            byte coreIdx = (byte)(c * 2);
            byte llc = (byte)(c < 8 ? 0 : 16);
            entries.Add(new RawCpuSetEntry((uint)(0x100 + c * 2), 0, (byte)(c * 2), coreIdx, llc, 0, 0, false));
            entries.Add(new RawCpuSetEntry((uint)(0x100 + c * 2 + 1), 0, (byte)(c * 2 + 1), coreIdx, llc, 0, 0, false));
        }

        var topo = CpuTopologyDetector.Analyze("AMD Ryzen 9 9950X3D", entries);

        Assert.Equal(CpuArchitectureKind.MultiCcd, topo.ArchitectureKind);
        Assert.Equal(2, topo.CcdCount);
        Assert.Equal(0x0000FFFFUL, topo.ResolveMask(CorePreset.Ccd0Only));
        Assert.Equal(0xFFFF0000UL, topo.ResolveMask(CorePreset.Ccd1Only));
        Assert.Contains(CorePreset.Ccd0Only, topo.GetAvailablePresets());
        Assert.Equal(CorePreset.Ccd0Only, topo.GetDefaultSuggestedPreset());

        uint[] ccd0CpuSetIds = topo.ResolveCpuSetIds(CorePreset.Ccd0Only);
        Assert.Equal(16, ccd0CpuSetIds.Length);
        Assert.Equal(Enumerable.Range(0, 16).Select(i => (uint)(0x100 + i)).ToArray(), ccd0CpuSetIds);
    }
}
