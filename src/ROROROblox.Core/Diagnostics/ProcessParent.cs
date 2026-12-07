using System.Runtime.InteropServices;

namespace ROROROblox.Core.Diagnostics;

/// <summary>
/// Reads another process's parent pid via <c>NtQueryInformationProcess</c> with
/// <c>ProcessBasicInformation</c> (0), on a handle opened with only
/// <c>PROCESS_QUERY_LIMITED_INFORMATION</c>, the same shape as <see cref="ProcessCommandLine"/>.
/// <b>Never throws.</b> Any failure returns null, and callers treat null as "unknown"
/// (<see cref="TrayOwner"/> then names nobody; log detail only since 2026-12-06).
///
/// <para>Windows never clears or re-points this value, so it can name a process that has exited and
/// whose pid was reused. It is only ever matched against an exit RoRoRo saw at the same moment.</para>
/// </summary>
public static class ProcessParent
{
    private const uint ProcessQueryLimitedInformation = 0x1000;
    private const int ProcessBasicInformation = 0;

    public static int? TryRead(int pid)
    {
        IntPtr handle = IntPtr.Zero;
        IntPtr buffer = IntPtr.Zero;
        try
        {
            handle = OpenProcess(ProcessQueryLimitedInformation, false, pid);
            if (handle == IntPtr.Zero)
            {
                return null;
            }

            // PROCESS_BASIC_INFORMATION is six pointer-sized slots (the two 32-bit members are padded):
            // ExitStatus, PebBaseAddress, AffinityMask, BasePriority, UniqueProcessId,
            // InheritedFromUniqueProcessId.
            var size = IntPtr.Size * 6;
            buffer = Marshal.AllocHGlobal(size);
            var status = NtQueryInformationProcess(handle, ProcessBasicInformation, buffer, (uint)size, out _);
            if (status < 0)
            {
                return null;
            }

            var parent = Marshal.ReadIntPtr(buffer, IntPtr.Size * 5).ToInt64();
            return parent is > 0 and <= int.MaxValue ? (int)parent : null;
        }
        catch
        {
            return null;
        }
        finally
        {
            if (buffer != IntPtr.Zero) { Marshal.FreeHGlobal(buffer); }
            if (handle != IntPtr.Zero) { CloseHandle(handle); }
        }
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr OpenProcess(uint desiredAccess, [MarshalAs(UnmanagedType.Bool)] bool inheritHandle, int processId);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CloseHandle(IntPtr handle);

    [DllImport("ntdll.dll")]
    private static extern int NtQueryInformationProcess(IntPtr processHandle, int infoClass, IntPtr info, uint infoLength, out uint returnLength);
}
