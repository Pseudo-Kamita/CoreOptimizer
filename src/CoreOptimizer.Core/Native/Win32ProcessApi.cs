using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text;
using CoreOptimizer.Core.Models;

namespace CoreOptimizer.Core.Native;

public readonly record struct ProcessSnapshotEntry(int Pid, int ParentPid, string ExeFile);

public readonly record struct SystemProcessorPerfSample(long IdleTime, long KernelTime, long UserTime);

public enum ProcessApplyOutcome
{
    Applied,
    AlreadyCompliant,
    AccessDenied,
    Exited,
    Failed
}

public static class Win32ProcessApi
{
    public const uint PROCESS_SET_INFORMATION = 0x0200;
    public const uint PROCESS_QUERY_INFORMATION = 0x0400;
    public const uint PROCESS_QUERY_LIMITED_INFORMATION = 0x1000;
    public const uint PROCESS_SET_LIMITED_INFORMATION = 0x2000;

    private const uint TH32CS_SNAPPROCESS = 0x00000002;
    private const int ProcessPowerThrottling = 4;
    private const uint PROCESS_POWER_THROTTLING_CURRENT_VERSION = 1;
    private const uint PROCESS_POWER_THROTTLING_EXECUTION_SPEED = 0x1;
    private const int SystemProcessorPerformanceInformation = 8;

    private static readonly IntPtr InvalidHandleValue = new(-1);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct PROCESSENTRY32W
    {
        public uint dwSize;
        public uint cntUsage;
        public uint th32ProcessID;
        public UIntPtr th32DefaultHeapID;
        public uint th32ModuleID;
        public uint cntThreads;
        public uint th32ParentProcessID;
        public int pcPriClassBase;
        public uint dwFlags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
        public string szExeFile;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct PROCESS_POWER_THROTTLING_STATE
    {
        public uint Version;
        public uint ControlMask;
        public uint StateMask;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct SYSTEM_PROCESSOR_PERFORMANCE_INFORMATION
    {
        public long IdleTime;
        public long KernelTime;
        public long UserTime;
        public long DpcTime;
        public long InterruptTime;
        public uint InterruptCount;
        private uint _padding;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr CreateToolhelp32Snapshot(uint dwFlags, uint th32ProcessID);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool Process32FirstW(IntPtr hSnapshot, ref PROCESSENTRY32W lppe);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool Process32NextW(IntPtr hSnapshot, ref PROCESSENTRY32W lppe);

    [DllImport("kernel32.dll", SetLastError = true)]
    public static extern IntPtr OpenProcess(uint dwDesiredAccess, bool bInheritHandle, int dwProcessId);

    [DllImport("kernel32.dll", SetLastError = true)]
    public static extern bool CloseHandle(IntPtr hObject);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GetProcessAffinityMask(
        IntPtr hProcess,
        out UIntPtr lpProcessAffinityMask,
        out UIntPtr lpSystemAffinityMask);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool SetProcessAffinityMask(
        IntPtr hProcess,
        UIntPtr dwProcessAffinityMask);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool SetProcessDefaultCpuSets(
        IntPtr hProcess,
        uint[]? cpuSetIds,
        uint cpuSetIdCount);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool SetProcessInformation(
        IntPtr hProcess,
        int processInformationClass,
        ref PROCESS_POWER_THROTTLING_STATE processInformation,
        uint processInformationSize);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool SetPriorityClass(IntPtr hProcess, uint dwPriorityClass);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern uint GetPriorityClass(IntPtr hProcess);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool QueryFullProcessImageNameW(
        IntPtr hProcess,
        uint dwFlags,
        [Out] StringBuilder lpExeName,
        ref uint lpdwSize);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GetProcessTimes(
        IntPtr hProcess,
        out long lpCreationTime,
        out long lpExitTime,
        out long lpKernelTime,
        out long lpUserTime);

    [DllImport("ntdll.dll")]
    private static extern int NtQuerySystemInformation(
        int systemInformationClass,
        IntPtr systemInformation,
        int systemInformationLength,
        out int returnLength);

    public static bool IsCurrentProcessElevated()
    {
        try
        {
            using var identity = WindowsIdentity.GetCurrent();
            var principal = new WindowsPrincipal(identity);
            return principal.IsInRole(WindowsBuiltInRole.Administrator);
        }
        catch
        {
            return false;
        }
    }

    public static List<ProcessSnapshotEntry> EnumerateProcessSnapshots()
    {
        var result = new List<ProcessSnapshotEntry>(256);
        IntPtr snapshot = CreateToolhelp32Snapshot(TH32CS_SNAPPROCESS, 0);
        if (snapshot == IntPtr.Zero || snapshot == InvalidHandleValue)
        {
            return result;
        }

        try
        {
            var entry = new PROCESSENTRY32W { dwSize = (uint)Marshal.SizeOf<PROCESSENTRY32W>() };
            if (!Process32FirstW(snapshot, ref entry))
            {
                return result;
            }

            do
            {
                if (entry.th32ProcessID > 4 && !string.IsNullOrEmpty(entry.szExeFile))
                {
                    result.Add(new ProcessSnapshotEntry(
                        (int)entry.th32ProcessID,
                        (int)entry.th32ParentProcessID,
                        entry.szExeFile));
                }
            } while (Process32NextW(snapshot, ref entry));
        }
        finally
        {
            CloseHandle(snapshot);
        }

        return result;
    }

    public static string? TryGetExecutablePath(int pid)
    {
        IntPtr hProcess = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, false, pid);
        if (hProcess == IntPtr.Zero) return null;

        try
        {
            var sb = new StringBuilder(512);
            uint size = (uint)sb.Capacity;
            if (QueryFullProcessImageNameW(hProcess, 0, sb, ref size))
            {
                return sb.ToString();
            }
            return null;
        }
        finally
        {
            CloseHandle(hProcess);
        }
    }

    public static bool TryGetProcessTimesTicks(int pid, out long totalCpuTicks)
    {
        totalCpuTicks = 0;
        IntPtr hProcess = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, false, pid);
        if (hProcess == IntPtr.Zero) return false;

        try
        {
            if (GetProcessTimes(hProcess, out _, out _, out long kernel, out long user))
            {
                totalCpuTicks = kernel + user;
                return true;
            }
            return false;
        }
        finally
        {
            CloseHandle(hProcess);
        }
    }

    public static bool TryGetProcessAffinityMask(int pid, out ulong processMask, out ulong systemMask)
    {
        processMask = 0;
        systemMask = 0;

        IntPtr hProcess = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, false, pid);
        if (hProcess == IntPtr.Zero) return false;

        try
        {
            if (GetProcessAffinityMask(hProcess, out UIntPtr proc, out UIntPtr sys))
            {
                processMask = proc.ToUInt64();
                systemMask = sys.ToUInt64();
                return true;
            }
            return false;
        }
        finally
        {
            CloseHandle(hProcess);
        }
    }

    public static ProcessApplyOutcome ApplyHardAffinity(int pid, ulong targetMask, out int win32Error)
    {
        win32Error = 0;
        if (targetMask == 0)
        {
            return ProcessApplyOutcome.Failed;
        }

        IntPtr hProcess = OpenProcess(PROCESS_SET_INFORMATION | PROCESS_QUERY_LIMITED_INFORMATION, false, pid);
        if (hProcess == IntPtr.Zero)
        {
            win32Error = Marshal.GetLastWin32Error();
            return ClassifyOpenError(win32Error);
        }

        try
        {
            if (!GetProcessAffinityMask(hProcess, out UIntPtr currentProc, out UIntPtr systemMask))
            {
                win32Error = Marshal.GetLastWin32Error();
                return ClassifyCallError(win32Error);
            }

            ulong effectiveMask = targetMask & systemMask.ToUInt64();
            if (effectiveMask == 0)
            {
                effectiveMask = systemMask.ToUInt64();
            }

            if (currentProc.ToUInt64() == effectiveMask)
            {
                return ProcessApplyOutcome.AlreadyCompliant;
            }

            if (!SetProcessAffinityMask(hProcess, new UIntPtr(effectiveMask)))
            {
                win32Error = Marshal.GetLastWin32Error();
                return ClassifyCallError(win32Error);
            }

            // Clear any prior Soft CPU Sets override so Hard Affinity behaves cleanly
            SetProcessDefaultCpuSets(hProcess, null, 0);
            return ProcessApplyOutcome.Applied;
        }
        finally
        {
            CloseHandle(hProcess);
        }
    }

    public static ProcessApplyOutcome ApplySoftCpuSets(int pid, uint[] cpuSetIds, out int win32Error)
    {
        win32Error = 0;
        IntPtr hProcess = OpenProcess(PROCESS_SET_INFORMATION | PROCESS_QUERY_LIMITED_INFORMATION, false, pid);
        if (hProcess == IntPtr.Zero)
        {
            win32Error = Marshal.GetLastWin32Error();
            return ClassifyOpenError(win32Error);
        }

        try
        {
            // Ensure hard affinity is open to all system cores so Soft CPU Sets works freely
            if (GetProcessAffinityMask(hProcess, out UIntPtr currentProc, out UIntPtr systemMask) &&
                currentProc != systemMask)
            {
                SetProcessAffinityMask(hProcess, systemMask);
            }

            bool ok = cpuSetIds.Length == 0
                ? SetProcessDefaultCpuSets(hProcess, null, 0)
                : SetProcessDefaultCpuSets(hProcess, cpuSetIds, (uint)cpuSetIds.Length);

            if (!ok)
            {
                win32Error = Marshal.GetLastWin32Error();
                return ClassifyCallError(win32Error);
            }

            return ProcessApplyOutcome.Applied;
        }
        finally
        {
            CloseHandle(hProcess);
        }
    }

    public static ProcessApplyOutcome ApplyPriority(int pid, OptionalPriority priority, out int win32Error)
    {
        win32Error = 0;
        if (priority == OptionalPriority.Unchanged)
        {
            return ProcessApplyOutcome.AlreadyCompliant;
        }

        uint targetPriority = priority switch
        {
            OptionalPriority.Idle => 0x00000040,
            OptionalPriority.BelowNormal => 0x00004000,
            OptionalPriority.Normal => 0x00000020,
            OptionalPriority.AboveNormal => 0x00008000,
            OptionalPriority.High => 0x00000080,
            _ => 0x00000020
        };

        IntPtr hProcess = OpenProcess(PROCESS_SET_INFORMATION | PROCESS_QUERY_LIMITED_INFORMATION, false, pid);
        if (hProcess == IntPtr.Zero)
        {
            win32Error = Marshal.GetLastWin32Error();
            return ClassifyOpenError(win32Error);
        }

        try
        {
            uint current = GetPriorityClass(hProcess);
            if (current == targetPriority)
            {
                return ProcessApplyOutcome.AlreadyCompliant;
            }

            if (!SetPriorityClass(hProcess, targetPriority))
            {
                win32Error = Marshal.GetLastWin32Error();
                return ClassifyCallError(win32Error);
            }

            return ProcessApplyOutcome.Applied;
        }
        finally
        {
            CloseHandle(hProcess);
        }
    }

    public static ProcessApplyOutcome ApplyEcoQoS(int pid, bool? enableEcoQoS, out int win32Error)
    {
        win32Error = 0;
        if (!enableEcoQoS.HasValue)
        {
            return ProcessApplyOutcome.AlreadyCompliant;
        }

        IntPtr hProcess = OpenProcess(PROCESS_SET_INFORMATION | PROCESS_QUERY_LIMITED_INFORMATION, false, pid);
        if (hProcess == IntPtr.Zero)
        {
            win32Error = Marshal.GetLastWin32Error();
            return ClassifyOpenError(win32Error);
        }

        try
        {
            var state = new PROCESS_POWER_THROTTLING_STATE
            {
                Version = PROCESS_POWER_THROTTLING_CURRENT_VERSION,
                ControlMask = PROCESS_POWER_THROTTLING_EXECUTION_SPEED,
                StateMask = enableEcoQoS.Value ? PROCESS_POWER_THROTTLING_EXECUTION_SPEED : 0u
            };

            if (!SetProcessInformation(
                hProcess,
                ProcessPowerThrottling,
                ref state,
                (uint)Marshal.SizeOf<PROCESS_POWER_THROTTLING_STATE>()))
            {
                win32Error = Marshal.GetLastWin32Error();
                return ClassifyCallError(win32Error);
            }

            return ProcessApplyOutcome.Applied;
        }
        finally
        {
            CloseHandle(hProcess);
        }
    }

    public static ProcessApplyOutcome RestoreDefaultScheduling(int pid, bool resetEcoQoS, bool resetPriorityToNormal)
    {
        IntPtr hProcess = OpenProcess(PROCESS_SET_INFORMATION | PROCESS_QUERY_LIMITED_INFORMATION, false, pid);
        if (hProcess == IntPtr.Zero)
        {
            int err = Marshal.GetLastWin32Error();
            return ClassifyOpenError(err);
        }

        try
        {
            if (GetProcessAffinityMask(hProcess, out UIntPtr currentProc, out UIntPtr systemMask) &&
                currentProc != systemMask)
            {
                SetProcessAffinityMask(hProcess, systemMask);
            }

            SetProcessDefaultCpuSets(hProcess, null, 0);

            if (resetEcoQoS)
            {
                var state = new PROCESS_POWER_THROTTLING_STATE
                {
                    Version = PROCESS_POWER_THROTTLING_CURRENT_VERSION,
                    ControlMask = 0,
                    StateMask = 0
                };
                SetProcessInformation(
                    hProcess,
                    ProcessPowerThrottling,
                    ref state,
                    (uint)Marshal.SizeOf<PROCESS_POWER_THROTTLING_STATE>());
            }

            if (resetPriorityToNormal)
            {
                SetPriorityClass(hProcess, 0x00000020);
            }

            return ProcessApplyOutcome.Applied;
        }
        finally
        {
            CloseHandle(hProcess);
        }
    }

    public static SystemProcessorPerfSample[] QueryProcessorPerformance(int logicalProcessorCount)
    {
        if (logicalProcessorCount <= 0)
        {
            return Array.Empty<SystemProcessorPerfSample>();
        }

        int structSize = Marshal.SizeOf<SYSTEM_PROCESSOR_PERFORMANCE_INFORMATION>();
        int bufferSize = structSize * logicalProcessorCount;
        IntPtr buffer = Marshal.AllocHGlobal(bufferSize);

        try
        {
            int status = NtQuerySystemInformation(
                SystemProcessorPerformanceInformation,
                buffer,
                bufferSize,
                out int returnLength);

            if (status != 0 || returnLength < structSize)
            {
                return Array.Empty<SystemProcessorPerfSample>();
            }

            int count = Math.Min(logicalProcessorCount, returnLength / structSize);
            var samples = new SystemProcessorPerfSample[count];
            for (int i = 0; i < count; i++)
            {
                var item = Marshal.PtrToStructure<SYSTEM_PROCESSOR_PERFORMANCE_INFORMATION>(
                    IntPtr.Add(buffer, i * structSize));
                samples[i] = new SystemProcessorPerfSample(item.IdleTime, item.KernelTime, item.UserTime);
            }
            return samples;
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
        }
    }

    private static ProcessApplyOutcome ClassifyOpenError(int err) => err switch
    {
        5 => ProcessApplyOutcome.AccessDenied,      // ERROR_ACCESS_DENIED
        87 => ProcessApplyOutcome.Exited,           // ERROR_INVALID_PARAMETER (PID gone)
        _ => ProcessApplyOutcome.Failed
    };

    private static ProcessApplyOutcome ClassifyCallError(int err) => err switch
    {
        5 => ProcessApplyOutcome.AccessDenied,      // ERROR_ACCESS_DENIED
        6 => ProcessApplyOutcome.Exited,            // ERROR_INVALID_HANDLE
        87 => ProcessApplyOutcome.Failed,
        _ => ProcessApplyOutcome.Failed
    };
}

public static class ProcessProtectionList
{
    private static readonly HashSet<string> ProtectedNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "system",
        "idle",
        "registry",
        "memory compression",
        "smss.exe",
        "csrss.exe",
        "wininit.exe",
        "services.exe",
        "lsass.exe",
        "lsaiso.exe",
        "winlogon.exe",
        "fontdrvhost.exe",
        "dwm.exe",
        "coreoptimizer.exe"
    };

    private static readonly HashSet<string> CommonWindowsSystemNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "svchost.exe",
        "conhost.exe",
        "taskhostw.exe",
        "sihost.exe",
        "ctfmon.exe",
        "runtimebroker.exe",
        "dllhost.exe",
        "searchindexer.exe",
        "searchhost.exe",
        "spoolsv.exe",
        "audiodg.exe",
        "msdtc.exe",
        "wudfhost.exe",
        "dashost.exe",
        "shellexperiencehost.exe",
        "startmenuexperiencehost.exe",
        "applicationframehost.exe",
        "textinputhost.exe",
        "lockapp.exe",
        "securityhealthservice.exe",
        "securityhealthsystray.exe",
        "smartscreen.exe",
        "msmpeng.exe",
        "nissrv.exe",
        "werfault.exe",
        "backgroundtaskhost.exe",
        "widgetservice.exe",
        "widgets.exe",
        "aggregatorhost.exe",
        "vmmem",
        "vmmemwsl"
    };

    public static bool IsProtected(string exeName) =>
        ProtectedNames.Contains(NormalizeExeName(exeName));

    public static bool IsSystemProcess(string exeName, string? executablePath)
    {
        string normalized = NormalizeExeName(exeName);
        if (ProtectedNames.Contains(normalized) || CommonWindowsSystemNames.Contains(normalized))
        {
            return true;
        }

        if (!string.IsNullOrEmpty(executablePath))
        {
            string winDir = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
            if (!string.IsNullOrEmpty(winDir) &&
                executablePath.StartsWith(winDir, StringComparison.OrdinalIgnoreCase) &&
                !executablePath.EndsWith("explorer.exe", StringComparison.OrdinalIgnoreCase) &&
                !executablePath.EndsWith("notepad.exe", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    public static string NormalizeExeName(string name)
    {
        if (string.IsNullOrWhiteSpace(name)) return string.Empty;
        string file = Path.GetFileName(name.Trim());
        return file.ToLowerInvariant();
    }
}
