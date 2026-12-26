using System.Windows;
using System.Windows.Controls;
using FauconConvert.App.ViewModels;

namespace FauconConvert.App.Views;

public partial class RemoveAudioView : UserControl
{
    public RemoveAudioView()
    {
        InitializeComponent();
    }

    private void OnDrop(object sender, DragEventArgs e)
    {
        if (DataContext is not RemoveAudioViewModel viewModel)
        {
            return;
        }

        if (e.Data.GetDataPresent(DataFormats.FileDrop) && e.Data.GetData(DataFormats.FileDrop) is string[] paths)
        {
            _ = viewModel.AddVideosAsync(paths);
        }
    }
}
