using System.Runtime.InteropServices;
using CoreOptimizer.Core.Models;
using Microsoft.Win32;

namespace CoreOptimizer.Core.Native;

public static class CpuTopologyDetector
{
    [StructLayout(LayoutKind.Sequential)]
    private struct SYSTEM_CPU_SET_INFORMATION
    {
        public uint Size;
        public uint Type;
        public uint Id;
        public ushort Group;
        public byte LogicalProcessorIndex;
        public byte CoreIndex;
        public byte LastLevelCacheIndex;
        public byte NumaNodeIndex;
        public byte EfficiencyClass;
        public byte AllFlags;
        public byte Reserved0;
        public byte SchedulingClass;
        public ushort Reserved1;
        public ulong AllocationTag;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GetSystemCpuSetInformation(
        IntPtr information,
        uint bufferLength,
        out uint returnedLength,
        IntPtr process,
        uint flags);

    public static string ReadCpuNameFromRegistry()
    {
        try
        {
            using var key = Registry.LocalMachine.OpenSubKey(@"HARDWARE\DESCRIPTION\System\CentralProcessor\0");
            var name = key?.GetValue("ProcessorNameString") as string;
            if (!string.IsNullOrWhiteSpace(name))
            {
                return string.Join(' ', name.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries));
            }
        }
        catch
        {
            // Ignore registry access failures and fall back to a generic name.
        }

        return "Unknown CPU";
    }

    public static IReadOnlyList<RawCpuSetEntry> QueryRawCpuSets()
    {
        GetSystemCpuSetInformation(IntPtr.Zero, 0, out uint requiredBytes, IntPtr.Zero, 0);
        if (requiredBytes == 0)
        {
            return Array.Empty<RawCpuSetEntry>();
        }

        IntPtr buffer = Marshal.AllocHGlobal((int)requiredBytes);
        try
        {
            if (!GetSystemCpuSetInformation(buffer, requiredBytes, out uint returnedBytes, IntPtr.Zero, 0))
            {
                return Array.Empty<RawCpuSetEntry>();
            }

            var entries = new List<RawCpuSetEntry>();
            int offset = 0;
            while (offset < (int)returnedBytes)
            {
                var info = Marshal.PtrToStructure<SYSTEM_CPU_SET_INFORMATION>(IntPtr.Add(buffer, offset));
                if (info.Size == 0)
                {
                    break;
                }

                if (info.Type == 0)
                {
                    entries.Add(new RawCpuSetEntry(
                        CpuSetId: info.Id,
                        Group: info.Group,
                        LogicalProcessorIndex: info.LogicalProcessorIndex,
                        CoreIndex: info.CoreIndex,
                        LastLevelCacheIndex: info.LastLevelCacheIndex,
                        NumaNodeIndex: info.NumaNodeIndex,
                        EfficiencyClass: info.EfficiencyClass,
                        IsParked: (info.AllFlags & 0x01) != 0));
                }

                offset += (int)info.Size;
            }

            return entries;
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
        }
    }

    public static CpuTopology Detect()
    {
        string cpuName = ReadCpuNameFromRegistry();
        IReadOnlyList<RawCpuSetEntry> entries = QueryRawCpuSets();

        if (entries.Count == 0)
        {
            // Fallback synthetic homogeneous entries if API returns nothing on legacy environments
            int count = Environment.ProcessorCount;
            var fallback = new List<RawCpuSetEntry>(count);
            for (int i = 0; i < count; i++)
            {
                fallback.Add(new RawCpuSetEntry(0, 0, (byte)i, (byte)i, 0, 0, 0, false));
            }
            entries = fallback;
        }

        return Analyze(cpuName, entries);
    }

    /// <summary>
    /// Pure deterministic topology classifier so every CPU generation (13700K, 13900K, Lunar Lake,
    /// Meteor Lake, AMD Dual-CCD, Homogeneous) can be verified cleanly without hardware mocking hacks.
    /// </summary>
    public static CpuTopology Analyze(string cpuName, IReadOnlyList<RawCpuSetEntry> rawEntries)
    {
        var ordered = rawEntries
            .OrderBy(e => e.Group)
            .ThenBy(e => e.LogicalProcessorIndex)
            .ToList();

        var distinctEfficiencyClasses = ordered
            .Select(e => e.EfficiencyClass)
            .Distinct()
            .OrderByDescending(c => c)
            .ToList();

        var distinctLlcIndices = ordered
            .Select(e => (e.Group, e.LastLevelCacheIndex))
            .Distinct()
            .OrderBy(x => x.Group)
            .ThenBy(x => x.LastLevelCacheIndex)
            .ToList();

        CpuArchitectureKind archKind;
        if (distinctEfficiencyClasses.Count >= 2)
        {
            archKind = CpuArchitectureKind.Hybrid;
        }
        else if (distinctLlcIndices.Count >= 2)
        {
            archKind = CpuArchitectureKind.MultiCcd;
        }
        else
        {
            archKind = CpuArchitectureKind.Homogeneous;
        }

        // Map (Group, LastLevelCacheIndex) -> 0-based CCD index when MultiCcd
        var llcToCcd = new Dictionary<(ushort Group, byte Llc), int>();
        if (archKind == CpuArchitectureKind.MultiCcd)
        {
            for (int i = 0; i < distinctLlcIndices.Count; i++)
            {
                llcToCcd[distinctLlcIndices[i]] = i;
            }
        }

        // On 3-tier Intel hybrids (Meteor Lake / Panther Lake), Windows 11 often assigns the same
        // EfficiencyClass to both compute E-cores and SoC-tile LP-E cores; split them via LLC membership
        // only when lower-tier cores appear both inside and outside P-core LLC domains.
        HashSet<(ushort Group, byte Llc)>? pCoreLlcs = null;
        bool splitLowerTierByLlc = false;
        if (archKind == CpuArchitectureKind.Hybrid && distinctEfficiencyClasses.Count == 2)
        {
            byte pEff = distinctEfficiencyClasses[0];
            byte lowerEff = distinctEfficiencyClasses[1];
            pCoreLlcs = ordered
                .Where(e => e.EfficiencyClass == pEff)
                .Select(e => (e.Group, e.LastLevelCacheIndex))
                .ToHashSet();

            bool hasSharedLlcLower = false;
            bool hasSeparateLlcLower = false;
            foreach (var e in ordered)
            {
                if (e.EfficiencyClass != lowerEff) continue;
                if (pCoreLlcs.Contains((e.Group, e.LastLevelCacheIndex)))
                {
                    hasSharedLlcLower = true;
                }
                else
                {
                    hasSeparateLlcLower = true;
                }
            }

            splitLowerTierByLlc = hasSharedLlcLower && hasSeparateLlcLower;
        }

        CoreKind ClassifyCoreKind(RawCpuSetEntry entry)
        {
            if (archKind != CpuArchitectureKind.Hybrid)
            {
                return CoreKind.Standard;
            }

            byte effClass = entry.EfficiencyClass;
            if (distinctEfficiencyClasses.Count == 2)
            {
                if (effClass == distinctEfficiencyClasses[0])
                {
                    return CoreKind.Performance;
                }

                if (splitLowerTierByLlc &&
                    pCoreLlcs is not null &&
                    !pCoreLlcs.Contains((entry.Group, entry.LastLevelCacheIndex)))
                {
                    return CoreKind.LowPowerEfficiency;
                }

                return CoreKind.Efficiency;
            }

            // 3+ efficiency tiers (e.g. Meteor Lake / Panther Lake: P > E > LP-E)
            if (effClass == distinctEfficiencyClasses[0])
            {
                return CoreKind.Performance;
            }
            if (effClass == distinctEfficiencyClasses[^1])
            {
                return CoreKind.LowPowerEfficiency;
            }
            return CoreKind.Efficiency;
        }

        // Group by physical core identity within a processor group to identify SMT siblings and ordinals.
        var physicalCoreFirstSeen = new Dictionary<(ushort Group, byte CoreIndex), int>();
        var kindPhysicalOrdinalMap = new Dictionary<(CoreKind Kind, ushort Group, byte CoreIndex), int>();
        var kindPhysicalCounters = new Dictionary<CoreKind, int>();

        var logicalProcessors = new List<LogicalProcessorInfo>(ordered.Count);

        foreach (var entry in ordered)
        {
            CoreKind kind = ClassifyCoreKind(entry);
            var physKey = (entry.Group, entry.CoreIndex);

            bool isSmtSibling;
            if (!physicalCoreFirstSeen.ContainsKey(physKey))
            {
                physicalCoreFirstSeen[physKey] = entry.LogicalProcessorIndex;
                isSmtSibling = false;
            }
            else
            {
                isSmtSibling = true;
            }

            var ordKey = (kind, entry.Group, entry.CoreIndex);
            if (!kindPhysicalOrdinalMap.TryGetValue(ordKey, out int ordinal))
            {
                kindPhysicalCounters.TryGetValue(kind, out int nextOrd);
                ordinal = nextOrd;
                kindPhysicalCounters[kind] = nextOrd + 1;
                kindPhysicalOrdinalMap[ordKey] = ordinal;
            }

            int ccdIndex = archKind == CpuArchitectureKind.MultiCcd
                ? llcToCcd[(entry.Group, entry.LastLevelCacheIndex)]
                : -1;

            logicalProcessors.Add(new LogicalProcessorInfo(
                LogicalProcessorIndex: entry.LogicalProcessorIndex,
                Group: entry.Group,
                CoreIndex: entry.CoreIndex,
                LastLevelCacheIndex: entry.LastLevelCacheIndex,
                NumaNodeIndex: entry.NumaNodeIndex,
                EfficiencyClass: entry.EfficiencyClass,
                CpuSetId: entry.CpuSetId,
                CoreKind: kind,
                CoreOrdinal: ordinal,
                IsSmtSibling: isSmtSibling,
                IsParked: entry.IsParked,
                CcdIndex: ccdIndex));
        }

        ulong allMask = 0, pMask = 0, pPhysMask = 0, eMask = 0, lpEMask = 0, physMask = 0;
        int pPhys = 0, pLog = 0, ePhys = 0, eLog = 0, lpEPhys = 0, lpELog = 0;
        bool hasMultiGroup = logicalProcessors.Any(lp => lp.Group != 0);

        ulong[] ccdMasks = archKind == CpuArchitectureKind.MultiCcd
            ? new ulong[distinctLlcIndices.Count]
            : Array.Empty<ulong>();
        int[] ccdCounts = archKind == CpuArchitectureKind.MultiCcd
            ? new int[distinctLlcIndices.Count]
            : Array.Empty<int>();

        foreach (var lp in logicalProcessors)
        {
            ulong bit = lp.BitMask;
            allMask |= bit;
            if (!lp.IsSmtSibling)
            {
                physMask |= bit;
            }

            switch (lp.CoreKind)
            {
                case CoreKind.Performance:
                    pLog++;
                    if (!lp.IsSmtSibling)
                    {
                        pPhys++;
                        pPhysMask |= bit;
                    }
                    pMask |= bit;
                    break;

                case CoreKind.Efficiency:
                    eLog++;
                    if (!lp.IsSmtSibling) ePhys++;
                    eMask |= bit;
                    break;

                case CoreKind.LowPowerEfficiency:
                    lpELog++;
                    if (!lp.IsSmtSibling) lpEPhys++;
                    eMask |= bit;
                    lpEMask |= bit;
                    break;

                case CoreKind.Standard:
                    if (lp.CcdIndex >= 0 && lp.CcdIndex < ccdMasks.Length)
                    {
                        ccdMasks[lp.CcdIndex] |= bit;
                        ccdCounts[lp.CcdIndex]++;
                    }
                    break;
            }
        }

        return new CpuTopology
        {
            CpuName = cpuName,
            ArchitectureKind = archKind,
            LogicalProcessors = logicalProcessors,
            TotalPhysicalCores = physicalCoreFirstSeen.Count,
            PCorePhysicalCount = pPhys,
            PCoreLogicalCount = pLog,
            ECorePhysicalCount = ePhys,
            ECoreLogicalCount = eLog,
            LpECorePhysicalCount = lpEPhys,
            LpECoreLogicalCount = lpELog,
            CcdCount = ccdMasks.Length,
            CcdLogicalCounts = ccdCounts,
            AllCoresMask = allMask,
            PCoresMask = pMask,
            PCoresPhysicalMask = pPhysMask,
            ECoresMask = eMask,
            LpECoresMask = lpEMask,
            PhysicalOnlyMask = physMask,
            CcdMasks = ccdMasks,
            HasMultipleGroups = hasMultiGroup
        };
    }
}
