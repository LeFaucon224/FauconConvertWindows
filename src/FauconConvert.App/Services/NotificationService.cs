using System.Runtime.InteropServices;

namespace FauconConvert.App.Services;

/// <summary>Réglages : « Afficher une notification » à la fin d'une
/// conversion. Appelle Shell_NotifyIcon directement (plutôt que
/// System.Windows.Forms.NotifyIcon) pour éviter d'activer UseWindowsForms,
/// ce qui rendrait des noms comme UserControl/Application ambigus dans tout
/// le projet WPF.</summary>
internal static class NotificationService
{
    private const uint NimAdd = 0x00000000;
    private const uint NimDelete = 0x00000002;
    private const uint NifIcon = 0x00000002;
    private const uint NifMessage = 0x00000001;
    private const uint NifInfo = 0x00000010;
    private const uint NiifInfo = 0x00000001;
    private static readonly IntPtr IdiInformation = new(32516);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct NotifyIconData
    {
        public int cbSize;
        public IntPtr hWnd;
        public uint uID;
        public uint uFlags;
        public uint uCallbackMessage;
        public IntPtr hIcon;

        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
        public string szTip;

        public uint dwState;
        public uint dwStateMask;

        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)]
        public string szInfo;

        public uint uTimeoutOrVersion;

        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)]
        public string szInfoTitle;

        public uint dwInfoFlags;
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern bool Shell_NotifyIconW(uint dwMessage, ref NotifyIconData lpData);

    [DllImport("user32.dll")]
    private static extern IntPtr LoadIcon(IntPtr hInstance, IntPtr lpIconName);

    public static void ShowCompleted(string fileName)
    {
        try
        {
            var data = new NotifyIconData
            {
                cbSize = Marshal.SizeOf<NotifyIconData>(),
                hWnd = IntPtr.Zero,
                uID = 1,
                uFlags = NifInfo | NifIcon | NifMessage,
                hIcon = LoadIcon(IntPtr.Zero, IdiInformation),
                szTip = "Faucon Convert",
                szInfo = $"{fileName} est prêt.",
                szInfoTitle = "Faucon Convert",
                dwInfoFlags = NiifInfo,
            };

            Shell_NotifyIconW(NimAdd, ref data);

            // L'icône doit rester le temps que la bulle s'affiche ; on la
            // retire quelques secondes plus tard sans bloquer l'appelant.
            _ = Task.Delay(6000).ContinueWith(_ =>
            {
                try
                {
                    Shell_NotifyIconW(NimDelete, ref data);
                }
                catch
                {
                    // Pas grave si l'icône ne peut pas être retirée proprement.
                }
            });
        }
        catch
        {
            // Une notification manquée n'empêche pas la conversion d'avoir réussi.
        }
    }
}
