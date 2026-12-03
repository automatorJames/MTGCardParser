using System.Runtime.InteropServices;

namespace ConsoleUtility;

/// <summary>
/// Opts this process out of Windows power throttling (EcoQoS). Windows 11 treats a process without a foreground window
/// as background work and, on a CPU with performance and efficiency cores, keeps it on the efficiency cores: an arena on
/// a 24-core i9 (8 performance cores, 16 efficiency) used only the 16 efficiency threads, leaving the 16 performance
/// threads idle, however many games it played at once. Opting out lets the scheduler use every core.
/// </summary>
static class FullSpeed
{
    const int ProcessPowerThrottling = 4;
    const uint ExecutionSpeed = 0x1;
    const uint IgnoreTimerResolution = 0x4;

    [StructLayout(LayoutKind.Sequential)]
    struct PowerThrottlingState
    {
        public uint Version;
        public uint ControlMask;
        public uint StateMask;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    static extern bool SetProcessInformation(IntPtr process, int informationClass, ref PowerThrottlingState information, int size);

    /// <summary>Turns throttling off for this process (and the threads it starts). Does nothing off Windows or where unsupported.</summary>
    public static void Request()
    {
        if (!OperatingSystem.IsWindowsVersionAtLeast(10, 0, 16299))
            return;
        // Control the execution-speed policy and set it off: HighQoS, whatever the process's window state.
        var state = new PowerThrottlingState { Version = 1, ControlMask = ExecutionSpeed | IgnoreTimerResolution, StateMask = 0 };
        try { SetProcessInformation(System.Diagnostics.Process.GetCurrentProcess().Handle, ProcessPowerThrottling, ref state, Marshal.SizeOf<PowerThrottlingState>()); }
        catch (Exception) { }
    }
}
