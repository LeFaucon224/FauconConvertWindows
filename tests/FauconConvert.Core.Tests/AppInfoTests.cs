using FauconConvert.Core;
using Xunit;

namespace FauconConvert.Core.Tests;

public class AppInfoTests
{
    [Fact]
    public void DisplayNameIsNotEmpty()
    {
        Assert.False(string.IsNullOrWhiteSpace(AppInfo.DisplayName));
    }

    [Fact]
    public void FeedbackEmailLooksLikeAnEmail()
    {
        Assert.Contains("@", AppInfo.FeedbackEmail);
    }
}
