using System.Windows.Forms;
using FauconConvert.Core;

namespace FauconConvert.App.Services;

/// <summary>Réglages : « Afficher une notification » à la fin d'une
/// conversion. Isolé dans son propre fichier car System.Windows.Forms et
/// System.Windows (WPF) partagent des noms de types (Application, etc.).</summary>
internal static class NotificationService
{
    public static void ShowCompleted(string fileName)
    {
        try
        {
            var icon = new NotifyIcon
            {
                Icon = System.Drawing.SystemIcons.Information,
                Visible = true,
                BalloonTipTitle = AppInfo.DisplayName,
                BalloonTipText = $"{fileName} est prêt.",
            };
            icon.BalloonTipClosed += (_, _) => icon.Dispose();
            icon.ShowBalloonTip(4000);
        }
        catch
        {
            // Une notification manquée n'empêche pas la conversion d'avoir réussi.
        }
    }
}
