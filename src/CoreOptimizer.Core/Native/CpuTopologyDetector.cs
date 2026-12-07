using System.Runtime.InteropServices;
using System.Runtime.Intrinsics.X86;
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

    [StructLayout(LayoutKind.Sequential)]
    private struct GROUP_AFFINITY
    {
        public UIntPtr Mask;
        public ushort Group;
        public ushort Reserved0;
        public ushort Reserved1;
        public ushort Reserved2;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GetSystemCpuSetInformation(
        IntPtr information,
        uint bufferLength,
        out uint returnedLength,
        IntPtr process,
        uint flags);

    [DllImport("kernel32.dll")]
    private static extern IntPtr GetCurrentThread();

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool SetThreadGroupAffinity(
        IntPtr hThread,
        [In] ref GROUP_AFFINITY groupAffinity,
        out GROUP_AFFINITY previousGroupAffinity);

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

    public static CpuVendor ReadVendorFromRegistry()
    {
        try
        {
            using var key = Registry.LocalMachine.OpenSubKey(@"HARDWARE\DESCRIPTION\System\CentralProcessor\0");
            var vendorId = key?.GetValue("VendorIdentifier") as string;
            if (!string.IsNullOrWhiteSpace(vendorId))
            {
                if (vendorId.Contains("GenuineIntel", StringComparison.OrdinalIgnoreCase))
                {
                    return CpuVendor.Intel;
                }
                if (vendorId.Contains("AuthenticAMD", StringComparison.OrdinalIgnoreCase))
                {
                    return CpuVendor.Amd;
                }
            }
        }
        catch
        {
            // Ignore registry access failures and infer from processor name if possible.
        }

        return CpuVendor.Unknown;
    }

    public static CpuVendor InferVendor(string cpuName, CpuVendor? vendorOverride = null)
    {
        if (vendorOverride.HasValue)
        {
            return vendorOverride.Value;
        }

        if (string.IsNullOrWhiteSpace(cpuName))
        {
            return CpuVendor.Unknown;
        }

        if (cpuName.Contains("AMD", StringComparison.OrdinalIgnoreCase) ||
            cpuName.Contains("Ryzen", StringComparison.OrdinalIgnoreCase) ||
            cpuName.Contains("Athlon", StringComparison.OrdinalIgnoreCase) ||
            cpuName.Contains("Threadripper", StringComparison.OrdinalIgnoreCase) ||
            cpuName.Contains("EPYC", StringComparison.OrdinalIgnoreCase))
        {
            return CpuVendor.Amd;
        }

        if (cpuName.Contains("Intel", StringComparison.OrdinalIgnoreCase) ||
            cpuName.Contains("Core(TM)", StringComparison.OrdinalIgnoreCase) ||
            cpuName.Contains("Core Ultra", StringComparison.OrdinalIgnoreCase) ||
            cpuName.Contains("Xeon", StringComparison.OrdinalIgnoreCase) ||
            cpuName.Contains("Pentium", StringComparison.OrdinalIgnoreCase) ||
            cpuName.Contains("Celeron", StringComparison.OrdinalIgnoreCase))
        {
            return CpuVendor.Intel;
        }

        return CpuVendor.Unknown;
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
        CpuVendor registryVendor = ReadVendorFromRegistry();
        CpuVendor? vendorOverride = registryVendor != CpuVendor.Unknown ? registryVendor : null;
        CpuVendor resolvedVendor = InferVendor(cpuName, vendorOverride);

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
        else if (resolvedVendor == CpuVendor.Amd &&
                 X86Base.IsSupported &&
                 entries.Select(e => e.EfficiencyClass).Distinct().Count() < 2)
        {
            entries = TryEnrichAmdHardwareCoreTypes(entries);
        }

        return Analyze(cpuName, entries, vendorOverride);
    }

    private static IReadOnlyList<RawCpuSetEntry> TryEnrichAmdHardwareCoreTypes(IReadOnlyList<RawCpuSetEntry> entries)
    {
        try
        {
            IReadOnlyList<RawCpuSetEntry> result = entries;
            using var done = new ManualResetEventSlim(false);
            var thread = new Thread(() =>
            {
                try
                {
                    var (maxExtEax, _, _, _) = X86Base.CpuId(unchecked((int)0x80000000), 0);
                    if ((uint)maxExtEax < 0x80000026u)
                    {
                        return;
                    }

                    var coreTypesByPhysicalCore = new Dictionary<(ushort Group, byte CoreIndex), byte>();
                    IntPtr currentThread = GetCurrentThread();

                    foreach (var entry in entries)
                    {
                        var key = (entry.Group, entry.CoreIndex);
                        if (coreTypesByPhysicalCore.ContainsKey(key))
                        {
                            continue;
                        }

                        if (entry.LogicalProcessorIndex >= 64)
                        {
                            return;
                        }

                        var affinity = new GROUP_AFFINITY
                        {
                            Mask = (UIntPtr)(1UL << entry.LogicalProcessorIndex),
                            Group = entry.Group
                        };

                        if (!SetThreadGroupAffinity(currentThread, ref affinity, out _))
                        {
                            return;
                        }

                        byte? detectedType = QueryAmdCoreTypeOnCurrentCpu();
                        if (!detectedType.HasValue)
                        {
                            return;
                        }

                        coreTypesByPhysicalCore[key] = detectedType.Value;
                    }

                    if (coreTypesByPhysicalCore.Count == 0)
                    {
                        return;
                    }

                    var distinctTypes = coreTypesByPhysicalCore.Values.Distinct().ToHashSet();
                    if (!distinctTypes.Contains(0) || !distinctTypes.Contains(1))
                    {
                        return;
                    }

                    var enriched = new List<RawCpuSetEntry>(entries.Count);
                    foreach (var entry in entries)
                    {
                        if (!coreTypesByPhysicalCore.TryGetValue((entry.Group, entry.CoreIndex), out byte ct))
                        {
                            return;
                        }

                        enriched.Add(entry with { HardwareCoreType = ct });
                    }

                    result = enriched;
                }
                catch
                {
                    // Fall back safely to OS EfficiencyClass / LLC topology if CPUID probing fails.
                }
                finally
                {
                    done.Set();
                }
            })
            {
                IsBackground = true,
                Name = "CpuIdCoreTypeProbe"
            };

            thread.Start();
            if (!done.Wait(1000))
            {
                return entries;
            }

            return result;
        }
        catch
        {
            return entries;
        }
    }

    private static byte? QueryAmdCoreTypeOnCurrentCpu()
    {
        for (int subleaf = 0; subleaf < 8; subleaf++)
        {
            var (_, ebx, ecx, _) = X86Base.CpuId(unchecked((int)0x80000026), subleaf);
            int levelType = (ecx >> 8) & 0xFF;
            if (levelType == 0)
            {
                break;
            }
            if (levelType == 1)
            {
                return (byte)(((uint)ebx >> 28) & 0x0F);
            }
        }

        return null;
    }

    /// <summary>
    /// Pure deterministic topology classifier so every CPU generation (13700K, 13900K, Lunar Lake,
    /// Meteor Lake, Panther Lake, AMD Dual-CCD, AMD Zen/Zen c, Homogeneous) can be verified cleanly
    /// without hardware mocking hacks.
    /// </summary>
    public static CpuTopology Analyze(
        string cpuName,
        IReadOnlyList<RawCpuSetEntry> rawEntries,
        CpuVendor? vendorOverride = null)
    {
        CpuVendor vendor = InferVendor(cpuName, vendorOverride);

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

        bool useAmdHardwareCoreTypes = false;
        if (vendor == CpuVendor.Amd &&
            distinctEfficiencyClasses.Count < 2 &&
            ordered.Count > 0 &&
            ordered.All(e => e.HardwareCoreType.HasValue))
        {
            var distinctHwTypes = ordered.Select(e => e.HardwareCoreType!.Value).Distinct().ToHashSet();
            useAmdHardwareCoreTypes = distinctHwTypes.Contains(0) && distinctHwTypes.Contains(1);
        }

        CpuArchitectureKind archKind;
        if (distinctEfficiencyClasses.Count >= 2 || useAmdHardwareCoreTypes)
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

        // On Intel hybrids (Lunar Lake / Meteor Lake / Panther Lake), compute E-cores share the P-core
        // LLC domain while SoC-tile LP-E cores sit outside P-core LLCs. Only reclassify separate-LLC
        // lower-tier cores as LP-E on Intel (when LLCs actually group multiple cores per domain);
        // AMD hybrid chips (e.g. Strix Point Zen 5 + Zen 5c) place dense Zen c cores in separate
        // CCX LLCs and must stay Efficiency (Zen c) rather than LP-E.
        HashSet<(ushort Group, byte Llc)>? pCoreLlcs = null;
        bool classifySeparateLlcAsLpE = false;
        if (vendor == CpuVendor.Intel &&
            archKind == CpuArchitectureKind.Hybrid &&
            distinctEfficiencyClasses.Count == 2)
        {
            byte pEff = distinctEfficiencyClasses[0];
            byte lowerEff = distinctEfficiencyClasses[1];
            pCoreLlcs = ordered
                .Where(e => e.EfficiencyClass == pEff)
                .Select(e => (e.Group, e.LastLevelCacheIndex))
                .ToHashSet();
            int pCorePhysicalCount = ordered
                .Where(e => e.EfficiencyClass == pEff)
                .Select(e => (e.Group, e.CoreIndex))
                .Distinct()
                .Count();

            bool llcIsSharedDomain = pCorePhysicalCount <= 1 || pCoreLlcs.Count < pCorePhysicalCount;
            bool hasSeparateLlcLower = ordered.Any(e =>
                e.EfficiencyClass == lowerEff &&
                !pCoreLlcs.Contains((e.Group, e.LastLevelCacheIndex)));

            classifySeparateLlcAsLpE = llcIsSharedDomain && hasSeparateLlcLower;
        }

        CoreKind ClassifyCoreKind(RawCpuSetEntry entry)
        {
            if (archKind != CpuArchitectureKind.Hybrid)
            {
                return CoreKind.Standard;
            }

            if (useAmdHardwareCoreTypes)
            {
                return entry.HardwareCoreType!.Value switch
                {
                    0 => CoreKind.Performance,
                    1 => CoreKind.Efficiency,
                    _ => CoreKind.LowPowerEfficiency
                };
            }

            byte effClass = entry.EfficiencyClass;
            if (distinctEfficiencyClasses.Count == 2)
            {
                if (effClass == distinctEfficiencyClasses[0])
                {
                    return CoreKind.Performance;
                }

                if (classifySeparateLlcAsLpE &&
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
                CcdIndex: ccdIndex,
                Vendor: vendor));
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
            Vendor = vendor,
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
