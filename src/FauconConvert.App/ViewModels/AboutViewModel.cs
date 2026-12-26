using System.Reflection;
using FauconConvert.Core;

namespace FauconConvert.App.ViewModels;

public sealed class AboutViewModel
{
    public string DisplayName => AppInfo.DisplayName;
    public string PublisherName => AppInfo.PublisherName;
    public string PublisherTagline => AppInfo.PublisherTagline;
    public string FounderName => AppInfo.FounderName;
    public string FeedbackEmail => AppInfo.FeedbackEmail;

    public string Version =>
        Assembly.GetExecutingAssembly().GetName().Version?.ToString(2) ?? "1.0";
}
