using System.Windows;
using System.Windows.Controls;
using FauconConvert.App.ViewModels;

namespace FauconConvert.App.Views;

public partial class ExtractAudioView : UserControl
{
    public ExtractAudioView()
    {
        InitializeComponent();
    }

    private void OnDrop(object sender, DragEventArgs e)
    {
        if (DataContext is not ExtractAudioViewModel viewModel)
        {
            return;
        }

        if (e.Data.GetDataPresent(DataFormats.FileDrop)
            && e.Data.GetData(DataFormats.FileDrop) is string[] { Length: > 0 } paths)
        {
            _ = viewModel.LoadAsync(paths[0]);
        }
    }
}
