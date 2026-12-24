using System.Windows;
using RestaurantModern.ViewModels;

namespace RestaurantModern.Dialogs;

public partial class RecipeModal : Window
{
    public RecipeModal(RecipeViewModel vm)
    {
        InitializeComponent();
        DataContext = vm;
        bool saved = false;
        void Refresh() => Dispatcher.InvokeAsync(async () =>
        {
            if (IsVisible && !vm.SaveCommand.IsExecuting) await vm.LoadStockAsync();
        });
        Loaded += async (_, _) =>
        {
            vm.StockChanged += Refresh;
            await vm.LoadStockAsync();
        };
        vm.Saved += () => { saved = true; DialogResult = true; };
        Closing += (_, e) => e.Cancel = !saved && vm.SaveCommand.IsExecuting;
        Closed += (_, _) => vm.StockChanged -= Refresh;
    }
}
