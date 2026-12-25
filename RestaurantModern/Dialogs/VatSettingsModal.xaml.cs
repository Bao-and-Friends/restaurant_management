using System.Windows;
using RestaurantModern.ViewModels;

namespace RestaurantModern.Dialogs;

public partial class VatSettingsModal : Window
{
    public VatSettingsModal(VatSettingsViewModel editor)
    {
        InitializeComponent();
        DataContext = editor;
        MaxHeight = SystemParameters.WorkArea.Height;
        Loaded += async (_, _) =>
        {
            editor.IsOpen = true;
            await editor.LoadAsync(reset: true);
        };
        Closing += (_, e) => e.Cancel = editor.SaveCommand.IsExecuting;
        Closed += (_, _) => editor.IsOpen = false;
    }
}
