using System.Runtime.InteropServices;

namespace FauconConvert.Core.Engine.Win32;

/// <summary>RG8 : empêcher la mise en veille pendant une conversion.</summary>
public static class PowerManagement
{
    private const uint EsContinuous = 0x80000000;
    private const uint EsSystemRequired = 0x00000001;
    private const uint EsDisplayRequired = 0x00000002;

    [DllImport("kernel32.dll")]
    private static extern uint SetThreadExecutionState(uint esFlags);

    public static void PreventSleep() => SetThreadExecutionState(EsContinuous | EsSystemRequired | EsDisplayRequired);

    public static void AllowSleep() => SetThreadExecutionState(EsContinuous);
}
