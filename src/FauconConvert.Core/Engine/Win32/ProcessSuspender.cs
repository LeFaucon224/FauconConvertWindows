using System.Runtime.InteropServices;

namespace FauconConvert.Core.Engine.Win32;

/// <summary>Windows n'a pas d'équivalent direct de SIGSTOP/SIGCONT : on
/// suspend et on reprend tout le processus avec les fonctions non
/// documentées mais stables de ntdll, comme demandé par le cahier des
/// charges pour mettre en pause une conversion.</summary>
public static class ProcessSuspender
{
    public static void Suspend(IntPtr processHandle) => NtSuspendProcess(processHandle);

    public static void Resume(IntPtr processHandle) => NtResumeProcess(processHandle);

    [DllImport("ntdll.dll")]
    private static extern int NtSuspendProcess(IntPtr processHandle);

    [DllImport("ntdll.dll")]
    private static extern int NtResumeProcess(IntPtr processHandle);
}
