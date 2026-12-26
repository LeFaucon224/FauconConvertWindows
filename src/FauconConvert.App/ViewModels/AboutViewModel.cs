using System.Diagnostics;
using System.Reflection;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FauconConvert.Core;

namespace FauconConvert.App.ViewModels;

public partial class AboutViewModel : ObservableObject
{
    public string DisplayName => AppInfo.DisplayName;
    public string PublisherName => AppInfo.PublisherName;
    public string PublisherTagline => AppInfo.PublisherTagline;
    public string FounderName => AppInfo.FounderName;
    public string FeedbackEmail => AppInfo.FeedbackEmail;

    public string Version =>
        Assembly.GetExecutingAssembly().GetName().Version?.ToString(2) ?? "1.0";

    [RelayCommand]
    private void OpenLicense() => OpenUrl("https://www.gnu.org/licenses/old-licenses/lgpl-2.1.html");

    [RelayCommand]
    private void OpenFFmpegSource() => OpenUrl("https://github.com/FFmpeg/FFmpeg");

    private static void OpenUrl(string url)
    {
        try
        {
            Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
        }
        catch
        {
            // Pas grave si le navigateur par défaut ne peut pas être ouvert.
        }
    }
}
