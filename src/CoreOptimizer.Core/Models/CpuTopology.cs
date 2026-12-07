namespace CoreOptimizer.Core.Models;

public enum CpuArchitectureKind
{
    Hybrid,
    MultiCcd,
    Homogeneous
}

public enum CoreKind
{
    Performance,
    Efficiency,
    LowPowerEfficiency,
    Standard
}

public enum CorePreset
{
    PCoresOnly,
    PCoresPhysicalOnly,
    ECoresOnly,
    LpECoresOnly,
    Ccd0Only,
    Ccd1Only,
    PhysicalOnly,
    AllCores,
    Custom
}

public enum CpuVendor
{
    Unknown,
    Intel,
    Amd
}

public sealed record RawCpuSetEntry(
    uint CpuSetId,
    ushort Group,
    byte LogicalProcessorIndex,
    byte CoreIndex,
    byte LastLevelCacheIndex,
    byte NumaNodeIndex,
    byte EfficiencyClass,
    bool IsParked,
    byte? HardwareCoreType = null);

public sealed record LogicalProcessorInfo(
    int LogicalProcessorIndex,
    ushort Group,
    byte CoreIndex,
    byte LastLevelCacheIndex,
    byte NumaNodeIndex,
    byte EfficiencyClass,
    uint CpuSetId,
    CoreKind CoreKind,
    int CoreOrdinal,
    bool IsSmtSibling,
    bool IsParked,
    int CcdIndex,
    CpuVendor Vendor = CpuVendor.Unknown)
{
    public ulong BitMask => Group == 0 && LogicalProcessorIndex is >= 0 and < 64
        ? 1UL << LogicalProcessorIndex
        : 0UL;

    public string ShortTag
    {
        get
        {
            string smtSuffix = Vendor == CpuVendor.Amd ? "-SMT" : "-HT";
            return CoreKind switch
            {
                CoreKind.Performance when Vendor == CpuVendor.Amd =>
                    IsSmtSibling ? $"Zen{CoreOrdinal}-SMT" : $"Zen{CoreOrdinal}",
                CoreKind.Efficiency when Vendor == CpuVendor.Amd =>
                    IsSmtSibling ? $"Zenc{CoreOrdinal}-SMT" : $"Zenc{CoreOrdinal}",
                CoreKind.LowPowerEfficiency when Vendor == CpuVendor.Amd =>
                    IsSmtSibling ? $"LP{CoreOrdinal}-SMT" : $"LP{CoreOrdinal}",
                CoreKind.Performance => IsSmtSibling ? $"P{CoreOrdinal}-HT" : $"P{CoreOrdinal}",
                CoreKind.Efficiency => IsSmtSibling ? $"E{CoreOrdinal}-HT" : $"E{CoreOrdinal}",
                CoreKind.LowPowerEfficiency => $"LPE{CoreOrdinal}",
                _ => CcdIndex >= 0
                    ? (IsSmtSibling ? $"CCD{CcdIndex}·C{CoreOrdinal}{smtSuffix}" : $"CCD{CcdIndex}·C{CoreOrdinal}")
                    : (IsSmtSibling ? $"C{CoreOrdinal}{smtSuffix}" : $"C{CoreOrdinal}")
            };
        }
    }
}

public sealed class CpuTopology
{
    public required string CpuName { get; init; }
    public required CpuArchitectureKind ArchitectureKind { get; init; }
    public CpuVendor Vendor { get; init; } = CpuVendor.Unknown;
    public required IReadOnlyList<LogicalProcessorInfo> LogicalProcessors { get; init; }

    public int TotalLogicalProcessors => LogicalProcessors.Count;
    public int TotalPhysicalCores { get; init; }
    public int PCorePhysicalCount { get; init; }
    public int PCoreLogicalCount { get; init; }
    public int ECorePhysicalCount { get; init; }
    public int ECoreLogicalCount { get; init; }
    public int LpECorePhysicalCount { get; init; }
    public int LpECoreLogicalCount { get; init; }
    public int CcdCount { get; init; }
    public IReadOnlyList<int> CcdLogicalCounts { get; init; } = Array.Empty<int>();

    public ulong AllCoresMask { get; init; }
    public ulong PCoresMask { get; init; }
    public ulong PCoresPhysicalMask { get; init; }
    public ulong ECoresMask { get; init; }
    public ulong LpECoresMask { get; init; }
    public ulong PhysicalOnlyMask { get; init; }
    public IReadOnlyList<ulong> CcdMasks { get; init; } = Array.Empty<ulong>();

    public bool HasPCoreSmt => PCoreLogicalCount > PCorePhysicalCount;
    public bool HasAnySmt => TotalLogicalProcessors > TotalPhysicalCores;
    public bool HasECores => ECoreLogicalCount > 0;
    public bool HasLpECores => LpECoreLogicalCount > 0;
    public bool IsAmdHybrid => ArchitectureKind == CpuArchitectureKind.Hybrid && Vendor == CpuVendor.Amd;
    public bool IsIntelHybrid => ArchitectureKind == CpuArchitectureKind.Hybrid && Vendor == CpuVendor.Intel;
    public bool HasMultipleGroups { get; init; }

    public string FormatHeaderSummary()
    {
        if (ArchitectureKind == CpuArchitectureKind.Hybrid && Vendor == CpuVendor.Intel)
        {
            var parts = new List<string>(3);
            if (PCoreLogicalCount > 0) parts.Add($"{PCorePhysicalCount}P ({PCoreLogicalCount}T)");
            if (ECoreLogicalCount > 0) parts.Add($"{ECorePhysicalCount}E ({ECoreLogicalCount}T)");
            if (LpECoreLogicalCount > 0) parts.Add($"{LpECorePhysicalCount} LP-E ({LpECoreLogicalCount}T)");
            if (parts.Count > 0)
            {
                return $"{CpuName}  ·  {string.Join(" + ", parts)}";
            }
        }
        else if (ArchitectureKind == CpuArchitectureKind.Hybrid && Vendor == CpuVendor.Amd)
        {
            var parts = new List<string>(3);
            if (PCoreLogicalCount > 0) parts.Add($"{PCorePhysicalCount} Zen ({PCoreLogicalCount}T)");
            if (ECoreLogicalCount > 0) parts.Add($"{ECorePhysicalCount} Zen c ({ECoreLogicalCount}T)");
            if (LpECoreLogicalCount > 0) parts.Add($"{LpECorePhysicalCount} LP ({LpECoreLogicalCount}T)");
            if (parts.Count > 0)
            {
                return $"{CpuName}  ·  {string.Join(" + ", parts)}";
            }
        }
        else if (ArchitectureKind == CpuArchitectureKind.MultiCcd)
        {
            return $"{CpuName}  ·  {CcdCount} CCDs ({TotalPhysicalCores}C / {TotalLogicalProcessors}T)";
        }

        return $"{CpuName}  ·  {TotalPhysicalCores}C / {TotalLogicalProcessors}T";
    }

    public ulong ResolveMask(CorePreset preset, ulong customMask = 0)
    {
        ulong raw = preset switch
        {
            CorePreset.PCoresOnly => PCoresMask != 0 ? PCoresMask : AllCoresMask,
            CorePreset.PCoresPhysicalOnly => PCoresPhysicalMask != 0
                ? PCoresPhysicalMask
                : (PCoresMask != 0 ? PCoresMask : PhysicalOnlyMask),
            CorePreset.ECoresOnly => ECoresMask != 0 ? ECoresMask : AllCoresMask,
            CorePreset.LpECoresOnly => LpECoresMask != 0
                ? LpECoresMask
                : (ECoresMask != 0 ? ECoresMask : AllCoresMask),
            CorePreset.Ccd0Only => CcdMasks.Count > 0 ? CcdMasks[0] : AllCoresMask,
            CorePreset.Ccd1Only => CcdMasks.Count > 1 ? CcdMasks[1] : (CcdMasks.Count > 0 ? CcdMasks[0] : AllCoresMask),
            CorePreset.PhysicalOnly => PhysicalOnlyMask != 0 ? PhysicalOnlyMask : AllCoresMask,
            CorePreset.AllCores => AllCoresMask,
            CorePreset.Custom => customMask & AllCoresMask,
            _ => AllCoresMask
        };

        return raw != 0 ? raw : AllCoresMask;
    }

    public uint[] ResolveCpuSetIds(CorePreset preset, ulong customMask = 0)
    {
        if (preset == CorePreset.AllCores)
        {
            return Array.Empty<uint>();
        }

        ulong mask = ResolveMask(preset, customMask);
        if (mask == 0 || mask == AllCoresMask)
        {
            return Array.Empty<uint>();
        }

        var ids = new List<uint>();
        foreach (var lp in LogicalProcessors)
        {
            if (lp.CpuSetId != 0 && lp.BitMask != 0 && (mask & lp.BitMask) != 0)
            {
                ids.Add(lp.CpuSetId);
            }
        }

        return ids.ToArray();
    }

    public IReadOnlyList<CorePreset> GetAvailablePresets()
    {
        var list = new List<CorePreset>();

        switch (ArchitectureKind)
        {
            case CpuArchitectureKind.Hybrid:
                list.Add(CorePreset.PCoresOnly);
                if (HasPCoreSmt)
                {
                    list.Add(CorePreset.PCoresPhysicalOnly);
                }
                if (HasECores)
                {
                    list.Add(CorePreset.ECoresOnly);
                }
                if (HasLpECores)
                {
                    list.Add(CorePreset.LpECoresOnly);
                }
                list.Add(CorePreset.AllCores);
                list.Add(CorePreset.Custom);
                break;

            case CpuArchitectureKind.MultiCcd:
                if (CcdCount >= 1) list.Add(CorePreset.Ccd0Only);
                if (CcdCount >= 2) list.Add(CorePreset.Ccd1Only);
                if (HasAnySmt) list.Add(CorePreset.PhysicalOnly);
                list.Add(CorePreset.AllCores);
                list.Add(CorePreset.Custom);
                break;

            default:
                if (HasAnySmt) list.Add(CorePreset.PhysicalOnly);
                list.Add(CorePreset.AllCores);
                list.Add(CorePreset.Custom);
                break;
        }

        return list;
    }

    public CorePreset GetDefaultSuggestedPreset() => ArchitectureKind switch
    {
        CpuArchitectureKind.Hybrid => CorePreset.PCoresOnly,
        CpuArchitectureKind.MultiCcd => CorePreset.Ccd0Only,
        _ => HasAnySmt ? CorePreset.PhysicalOnly : CorePreset.AllCores
    };

    public static string FormatMaskAsCoreRanges(ulong mask)
    {
        if (mask == 0) return "-";

        var ranges = new List<string>();
        int? start = null;
        int prev = -1;

        for (int i = 0; i < 64; i++)
        {
            bool set = (mask & (1UL << i)) != 0;
            if (set)
            {
                start ??= i;
                prev = i;
            }
            else if (start is not null)
            {
                ranges.Add(start.Value == prev ? $"{start.Value}" : $"{start.Value}–{prev}");
                start = null;
            }
        }

        if (start is not null)
        {
            ranges.Add(start.Value == prev ? $"{start.Value}" : $"{start.Value}–{prev}");
        }

        return "CPU " + string.Join(", ", ranges);
    }

    public static int PopCount(ulong mask) => System.Numerics.BitOperations.PopCount(mask);
}
