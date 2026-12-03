using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security;
using System.Security.Principal;
using System.Text;
using CoreOptimizer.Core.Native;
using Microsoft.Win32;

namespace CoreOptimizer.Core.Services;

public readonly record struct AutostartState(bool IsEnabled, bool IsAdminScheduledTask);

public static class AutostartService
{
    private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string RunValueName = "CoreOptimizer";
    public const string ScheduledTaskName = "CoreOptimizer_AutoStart";

    public static string GetExecutablePath()
    {
        return Environment.ProcessPath ?? Process.GetCurrentProcess().MainModule?.FileName
            ?? throw new InvalidOperationException("Cannot determine CoreOptimizer executable path.");
    }

    public static AutostartState GetState()
    {
        bool taskExists = ScheduledTaskExists();
        bool regExists = RegistryRunEntryExists();

        if (taskExists)
        {
            return new AutostartState(IsEnabled: true, IsAdminScheduledTask: true);
        }

        if (regExists)
        {
            return new AutostartState(IsEnabled: true, IsAdminScheduledTask: false);
        }

        return new AutostartState(IsEnabled: false, IsAdminScheduledTask: false);
    }

    public static void EnableStandardUser()
    {
        // Remove admin scheduled task if we are elevated or if it exists and is removable
        if (ScheduledTaskExists() && Win32ProcessApi.IsCurrentProcessElevated())
        {
            TryDeleteScheduledTask();
        }

        string exePath = GetExecutablePath();
        using RegistryKey key = Registry.CurrentUser.CreateSubKey(RunKeyPath);
        key.SetValue(RunValueName, $"\"{exePath}\" --minimized", RegistryValueKind.String);
    }

    public static void EnableAdminScheduledTask()
    {
        if (!Win32ProcessApi.IsCurrentProcessElevated())
        {
            throw new UnauthorizedAccessException("Administrator privileges are required to register the elevated autostart task.");
        }

        string exePath = GetExecutablePath();
        string userId = WindowsIdentity.GetCurrent().Name;
        string xml = BuildTaskSchedulerXml(userId, exePath);

        string tempXml = Path.Combine(Path.GetTempPath(), $"coreoptimizer_task_{Guid.NewGuid():N}.xml");
        try
        {
            // Task Scheduler schtasks.exe expects UTF-16 LE BOM for XML import with Unicode paths/usernames
            File.WriteAllText(tempXml, xml, Encoding.Unicode);
            (int exitCode, string output) = RunSchtasks($"/Create /TN \"{ScheduledTaskName}\" /XML \"{tempXml}\" /F");
            if (exitCode != 0)
            {
                throw new InvalidOperationException($"schtasks /Create failed ({exitCode}): {output}");
            }

            // Remove standard HKCU Run entry so Windows does not launch CoreOptimizer twice
            RemoveRegistryRunEntry();
        }
        finally
        {
            try { File.Delete(tempXml); } catch { /* ignore */ }
        }
    }

    public static void Disable()
    {
        RemoveRegistryRunEntry();
        if (ScheduledTaskExists())
        {
            if (!TryDeleteScheduledTask())
            {
                throw new UnauthorizedAccessException("Administrator privileges are required to remove the elevated autostart task.");
            }
        }
    }

    public static bool RequestElevatedHelper(string flag)
    {
        string exePath = GetExecutablePath();
        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = exePath,
                Arguments = flag,
                UseShellExecute = true,
                Verb = "runas"
            };
            using Process? proc = Process.Start(psi);
            if (proc is null) return false;
            proc.WaitForExit(30000);
            return proc.ExitCode == 0;
        }
        catch
        {
            return false;
        }
    }

    public static bool RestartAsAdmin(bool startMinimized = false)
    {
        string exePath = GetExecutablePath();
        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = exePath,
                Arguments = startMinimized ? "--allow-restart --minimized" : "--allow-restart",
                UseShellExecute = true,
                Verb = "runas"
            };
            Process? proc = Process.Start(psi);
            return proc is not null;
        }
        catch
        {
            return false;
        }
    }

    public static bool RestartAsStandardUser(bool startMinimized = false)
    {
        if (!Win32ProcessApi.IsCurrentProcessElevated())
        {
            return false;
        }

        string exePath = GetExecutablePath();
        string args = startMinimized ? "--allow-restart --minimized" : "--allow-restart";

        IntPtr currentToken = IntPtr.Zero;
        IntPtr shellProcess = IntPtr.Zero;
        IntPtr shellToken = IntPtr.Zero;
        IntPtr primaryToken = IntPtr.Zero;

        try
        {
            if (OpenProcessToken(Process.GetCurrentProcess().Handle, TOKEN_ADJUST_PRIVILEGES | TOKEN_QUERY, out currentToken))
            {
                if (LookupPrivilegeValueW(null, "SeIncreaseQuotaPrivilege", out LUID luid))
                {
                    var tp = new TOKEN_PRIVILEGES
                    {
                        PrivilegeCount = 1,
                        Luid = luid,
                        Attributes = SE_PRIVILEGE_ENABLED
                    };
                    AdjustTokenPrivileges(currentToken, false, ref tp, 0, IntPtr.Zero, IntPtr.Zero);
                }
            }

            uint shellPid = 0;
            IntPtr shellHwnd = GetShellWindow();
            if (shellHwnd != IntPtr.Zero)
            {
                GetWindowThreadProcessId(shellHwnd, out shellPid);
            }

            if (shellPid == 0)
            {
                using var explorer = Process.GetProcessesByName("explorer").FirstOrDefault();
                if (explorer is not null)
                {
                    shellPid = (uint)explorer.Id;
                }
            }

            if (shellPid == 0)
            {
                return false;
            }

            shellProcess = Win32ProcessApi.OpenProcess(Win32ProcessApi.PROCESS_QUERY_INFORMATION, false, (int)shellPid);
            if (shellProcess == IntPtr.Zero)
            {
                return false;
            }

            if (!OpenProcessToken(shellProcess, TOKEN_DUPLICATE, out shellToken))
            {
                return false;
            }

            if (!DuplicateTokenEx(shellToken, MAXIMUM_ALLOWED, IntPtr.Zero, SecurityImpersonation, TokenPrimary, out primaryToken))
            {
                return false;
            }

            var si = new STARTUPINFOW { cb = (uint)Marshal.SizeOf<STARTUPINFOW>() };
            var cmdLine = new StringBuilder($"\"{exePath}\" {args}");
            if (!CreateProcessWithTokenW(
                primaryToken,
                0,
                exePath,
                cmdLine,
                0,
                IntPtr.Zero,
                Path.GetDirectoryName(exePath),
                ref si,
                out PROCESS_INFORMATION pi))
            {
                return false;
            }

            if (pi.hThread != IntPtr.Zero) Win32ProcessApi.CloseHandle(pi.hThread);
            if (pi.hProcess != IntPtr.Zero) Win32ProcessApi.CloseHandle(pi.hProcess);
            return true;
        }
        catch
        {
            return false;
        }
        finally
        {
            if (primaryToken != IntPtr.Zero) Win32ProcessApi.CloseHandle(primaryToken);
            if (shellToken != IntPtr.Zero) Win32ProcessApi.CloseHandle(shellToken);
            if (shellProcess != IntPtr.Zero) Win32ProcessApi.CloseHandle(shellProcess);
            if (currentToken != IntPtr.Zero) Win32ProcessApi.CloseHandle(currentToken);
        }
    }

    private const uint TOKEN_DUPLICATE = 0x0002;
    private const uint TOKEN_QUERY = 0x0008;
    private const uint TOKEN_ADJUST_PRIVILEGES = 0x0020;
    private const uint SE_PRIVILEGE_ENABLED = 0x00000002;
    private const uint MAXIMUM_ALLOWED = 0x02000000;
    private const int SecurityImpersonation = 2;
    private const int TokenPrimary = 1;

    [StructLayout(LayoutKind.Sequential)]
    private struct LUID
    {
        public uint LowPart;
        public int HighPart;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct TOKEN_PRIVILEGES
    {
        public uint PrivilegeCount;
        public LUID Luid;
        public uint Attributes;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct STARTUPINFOW
    {
        public uint cb;
        public string? lpReserved;
        public string? lpDesktop;
        public string? lpTitle;
        public uint dwX;
        public uint dwY;
        public uint dwXSize;
        public uint dwYSize;
        public uint dwXCountChars;
        public uint dwYCountChars;
        public uint dwFillAttribute;
        public uint dwFlags;
        public ushort wShowWindow;
        public ushort cbReserved2;
        public IntPtr lpReserved2;
        public IntPtr hStdInput;
        public IntPtr hStdOutput;
        public IntPtr hStdError;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct PROCESS_INFORMATION
    {
        public IntPtr hProcess;
        public IntPtr hThread;
        public uint dwProcessId;
        public uint dwThreadId;
    }

    [DllImport("user32.dll")]
    private static extern IntPtr GetShellWindow();

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

    [DllImport("advapi32.dll", SetLastError = true)]
    private static extern bool OpenProcessToken(IntPtr processHandle, uint desiredAccess, out IntPtr tokenHandle);

    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool LookupPrivilegeValueW(string? lpSystemName, string lpName, out LUID lpLuid);

    [DllImport("advapi32.dll", SetLastError = true)]
    private static extern bool AdjustTokenPrivileges(
        IntPtr tokenHandle,
        bool disableAllPrivileges,
        ref TOKEN_PRIVILEGES newState,
        uint bufferLength,
        IntPtr previousState,
        IntPtr returnLength);

    [DllImport("advapi32.dll", SetLastError = true)]
    private static extern bool DuplicateTokenEx(
        IntPtr hExistingToken,
        uint dwDesiredAccess,
        IntPtr lpTokenAttributes,
        int impersonationLevel,
        int tokenType,
        out IntPtr phNewToken);

    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool CreateProcessWithTokenW(
        IntPtr hToken,
        uint dwLogonFlags,
        string? lpApplicationName,
        StringBuilder lpCommandLine,
        uint dwCreationFlags,
        IntPtr lpEnvironment,
        string? lpCurrentDirectory,
        ref STARTUPINFOW lpStartupInfo,
        out PROCESS_INFORMATION lpProcessInformation);

    private static bool RegistryRunEntryExists()
    {
        try
        {
            using RegistryKey? key = Registry.CurrentUser.OpenSubKey(RunKeyPath, writable: false);
            return key?.GetValue(RunValueName) is string s && !string.IsNullOrWhiteSpace(s);
        }
        catch
        {
            return false;
        }
    }

    private static void RemoveRegistryRunEntry()
    {
        try
        {
            using RegistryKey? key = Registry.CurrentUser.OpenSubKey(RunKeyPath, writable: true);
            key?.DeleteValue(RunValueName, throwOnMissingValue: false);
        }
        catch
        {
            // Ignore missing entry
        }
    }

    private static bool ScheduledTaskExists()
    {
        (int exitCode, _) = RunSchtasks($"/Query /TN \"{ScheduledTaskName}\"");
        return exitCode == 0;
    }

    private static bool TryDeleteScheduledTask()
    {
        (int exitCode, _) = RunSchtasks($"/Delete /TN \"{ScheduledTaskName}\" /F");
        return exitCode == 0;
    }

    private static (int ExitCode, string Output) RunSchtasks(string arguments)
    {
        var psi = new ProcessStartInfo
        {
            FileName = "schtasks.exe",
            Arguments = arguments,
            CreateNoWindow = true,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };

        using var proc = Process.Start(psi);
        if (proc is null) return (-1, "Failed to start schtasks.exe");

        string stdout = proc.StandardOutput.ReadToEnd();
        string stderr = proc.StandardError.ReadToEnd();
        proc.WaitForExit(10000);
        return (proc.ExitCode, (stdout + "\n" + stderr).Trim());
    }

    internal static string BuildTaskSchedulerXml(string userId, string exePath)
    {
        string escapedUser = SecurityElement.Escape(userId) ?? userId;
        string escapedExe = SecurityElement.Escape(exePath) ?? exePath;

        return $"""
<?xml version="1.0" encoding="UTF-16"?>
<Task version="1.4" xmlns="http://schemas.microsoft.com/windows/2004/02/mit/task">
  <RegistrationInfo>
    <Description>Core Optimizer Hybrid CPU Process Manager (Minimized Autostart)</Description>
  </RegistrationInfo>
  <Triggers>
    <LogonTrigger>
      <Enabled>true</Enabled>
      <UserId>{escapedUser}</UserId>
      <Delay>PT2S</Delay>
    </LogonTrigger>
  </Triggers>
  <Principals>
    <Principal id="Author">
      <UserId>{escapedUser}</UserId>
      <LogonType>InteractiveToken</LogonType>
      <RunLevel>HighestAvailable</RunLevel>
    </Principal>
  </Principals>
  <Settings>
    <MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy>
    <DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>
    <StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>
    <AllowHardTerminate>true</AllowHardTerminate>
    <StartWhenAvailable>true</StartWhenAvailable>
    <RunOnlyIfNetworkAvailable>false</RunOnlyIfNetworkAvailable>
    <IdleSettings>
      <StopOnIdleEnd>false</StopOnIdleEnd>
      <RestartOnIdle>false</RestartOnIdle>
    </IdleSettings>
    <AllowStartOnDemand>true</AllowStartOnDemand>
    <Enabled>true</Enabled>
    <Hidden>false</Hidden>
    <RunOnlyIfIdle>false</RunOnlyIfIdle>
    <DisallowStartOnRemoteAppSession>false</DisallowStartOnRemoteAppSession>
    <UseUnifiedSchedulingEngine>true</UseUnifiedSchedulingEngine>
    <WakeToRun>false</WakeToRun>
    <ExecutionTimeLimit>PT0S</ExecutionTimeLimit>
    <Priority>7</Priority>
  </Settings>
  <Actions Context="Author">
    <Exec>
      <Command>{escapedExe}</Command>
      <Arguments>--minimized</Arguments>
    </Exec>
  </Actions>
</Task>
""";
    }
}
