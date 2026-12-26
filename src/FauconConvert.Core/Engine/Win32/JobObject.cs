using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace FauconConvert.Core.Engine.Win32;

/// <summary>Un « Job Object » Windows : tout processus qui y est rattaché est
/// arrêté automatiquement si ce Job est fermé (donc si l'application se ferme
/// ou plante), pour que FFmpeg ne continue jamais seul en arrière-plan
/// (cahier des charges : « Fermeture ou plantage »).</summary>
public sealed class JobObject : IDisposable
{
    private readonly SafeJobObjectHandle _handle;

    public JobObject()
    {
        _handle = new SafeJobObjectHandle(NativeMethods.CreateJobObjectW(IntPtr.Zero, null));
        if (_handle.IsInvalid)
        {
            throw new InvalidOperationException("Impossible de créer le Job Object Windows.");
        }

        var extendedInfo = new NativeMethods.JOBOBJECT_EXTENDED_LIMIT_INFORMATION
        {
            BasicLimitInformation = new NativeMethods.JOBOBJECT_BASIC_LIMIT_INFORMATION
            {
                LimitFlags = NativeMethods.JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE,
            },
        };

        var length = Marshal.SizeOf<NativeMethods.JOBOBJECT_EXTENDED_LIMIT_INFORMATION>();
        var pointer = Marshal.AllocHGlobal(length);
        try
        {
            Marshal.StructureToPtr(extendedInfo, pointer, false);
            var ok = NativeMethods.SetInformationJobObject(
                _handle,
                NativeMethods.JobObjectInfoType.ExtendedLimitInformation,
                pointer,
                (uint)length);
            if (!ok)
            {
                throw new InvalidOperationException("Impossible de configurer le Job Object Windows (kill-on-close).");
            }
        }
        finally
        {
            Marshal.FreeHGlobal(pointer);
        }
    }

    /// <summary>Rattache un processus déjà démarré à ce Job. Silencieux en cas
    /// d'échec (par exemple si le processus est déjà rattaché à un autre job) :
    /// ce n'est pas une raison de faire échouer la conversion elle-même.</summary>
    public void Assign(IntPtr processHandle)
    {
        NativeMethods.AssignProcessToJobObject(_handle, processHandle);
    }

    public void Dispose() => _handle.Dispose();

    private sealed class SafeJobObjectHandle : SafeHandleZeroOrMinusOneIsInvalid
    {
        public SafeJobObjectHandle(IntPtr handle) : base(true)
        {
            SetHandle(handle);
        }

        protected override bool ReleaseHandle() => NativeMethods.CloseHandle(handle);
    }
}

internal static class NativeMethods
{
    public const uint JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE = 0x2000;

    public enum JobObjectInfoType
    {
        ExtendedLimitInformation = 9,
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct JOBOBJECT_BASIC_LIMIT_INFORMATION
    {
        public long PerProcessUserTimeLimit;
        public long PerJobUserTimeLimit;
        public uint LimitFlags;
        public UIntPtr MinimumWorkingSetSize;
        public UIntPtr MaximumWorkingSetSize;
        public uint ActiveProcessLimit;
        public UIntPtr Affinity;
        public uint PriorityClass;
        public uint SchedulingClass;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct IO_COUNTERS
    {
        public ulong ReadOperationCount;
        public ulong WriteOperationCount;
        public ulong OtherOperationCount;
        public ulong ReadTransferCount;
        public ulong WriteTransferCount;
        public ulong OtherTransferCount;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct JOBOBJECT_EXTENDED_LIMIT_INFORMATION
    {
        public JOBOBJECT_BASIC_LIMIT_INFORMATION BasicLimitInformation;
        public IO_COUNTERS IoInfo;
        public UIntPtr ProcessMemoryLimit;
        public UIntPtr JobMemoryLimit;
        public UIntPtr PeakProcessMemoryUsed;
        public UIntPtr PeakJobMemoryUsed;
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    public static extern IntPtr CreateJobObjectW(IntPtr lpJobAttributes, string? lpName);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool SetInformationJobObject(
        SafeHandle jobHandle,
        JobObjectInfoType infoType,
        IntPtr lpJobObjectInfo,
        uint cbJobObjectInfoLength);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool AssignProcessToJobObject(SafeHandle jobHandle, IntPtr processHandle);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool CloseHandle(IntPtr handle);
}
