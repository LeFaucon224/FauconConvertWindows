using System.Windows;
using System.Windows.Controls;
using FauconConvert.App.ViewModels;

namespace FauconConvert.App.Views;

public partial class CompressView : UserControl
{
    public CompressView()
    {
        InitializeComponent();
    }

    private void OnDrop(object sender, DragEventArgs e)
    {
        if (DataContext is not CompressViewModel viewModel)
        {
            return;
        }

        if (e.Data.GetDataPresent(DataFormats.FileDrop) && e.Data.GetData(DataFormats.FileDrop) is string[] paths)
        {
            _ = viewModel.AddVideosAsync(paths);
        }
    }
}
