using System.Windows;
using RestaurantModern.ViewModels;

namespace RestaurantModern.Dialogs;

public partial class PromotionModal : Window
{
    public PromotionModal(PromotionEditorViewModel editor)
    {
        InitializeComponent();
        DataContext = editor;
        MaxHeight = SystemParameters.WorkArea.Height;
        Loaded += async (_, _) => await editor.LoadDishesAsync();
        bool saved = false;
        editor.Created += () =>
        {
            saved = true;
            DialogResult = true;
        };
        Closing += (_, e) => e.Cancel = editor.SaveCommand.IsExecuting && !saved;
    }
}
