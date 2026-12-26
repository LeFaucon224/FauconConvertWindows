using System.Windows;
using System.Windows.Controls;
using FauconConvert.App.ViewModels;

namespace FauconConvert.App.Views;

public partial class TrimView : UserControl
{
    public TrimView()
    {
        InitializeComponent();
    }

    private void OnDrop(object sender, DragEventArgs e)
    {
        if (DataContext is not TrimViewModel viewModel)
        {
            return;
        }

        if (e.Data.GetDataPresent(DataFormats.FileDrop) && e.Data.GetData(DataFormats.FileDrop) is string[] paths && paths.Length > 0)
        {
            _ = viewModel.LoadAsync(paths[0]);
        }
    }
}
