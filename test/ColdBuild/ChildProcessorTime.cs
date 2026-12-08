using System;
using System.Runtime.InteropServices;

namespace ColdBuild;

/// <summary>
/// The user CPU time of this process's child processes that have exited, from <c>getrusage(RUSAGE_CHILDREN)</c>.
/// It counts each child and every descendant that the child waited for, as <c>/usr/bin/time</c> does, so the
/// difference across one <c>dotnet build</c> includes the compiler process that the build started.
/// </summary>
public static class ChildProcessorTime
{
    private const int RusageChildren = -1;

    /// <summary>The user CPU seconds of the exited children so far. Only Linux and macOS have <c>getrusage</c>.</summary>
    public static double UserSeconds()
    {
        if (OperatingSystem.IsWindows())
        {
            throw new PlatformNotSupportedException("Child CPU time is read with getrusage, which Windows does not have.");
        }

        if (GetResourceUsage(RusageChildren, out var usage) != 0)
        {
            throw new InvalidOperationException($"getrusage failed with errno {Marshal.GetLastPInvokeError()}.");
        }

        return usage.User.Seconds + (usage.User.Microseconds / 1_000_000.0);
    }

    [DllImport("libc", EntryPoint = "getrusage", SetLastError = true)]
    private static extern int GetResourceUsage(int who, out ResourceUsage usage);

    // tv_usec is a 32-bit field followed by padding on macOS and a 64-bit field on Linux. Both are
    // little-endian on the runners, so the low 32 bits at offset 8 hold the value on both.
    [StructLayout(LayoutKind.Sequential, Size = 16)]
    private struct TimeValue
    {
        public long Seconds;
        public int Microseconds;
    }

    // struct rusage is two timevals and fourteen longs on Linux and macOS.
    [StructLayout(LayoutKind.Sequential, Size = 144)]
    private struct ResourceUsage
    {
        public TimeValue User;
        public TimeValue System;
    }
}
