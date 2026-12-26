using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using RestaurantModern.Dialogs;
using RestaurantModern.ViewModels;

namespace RestaurantModern.Views;

public partial class TakeawayView : UserControl
{
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(15) };

    public TakeawayView()
    {
        InitializeComponent();
        _timer.Tick += async (_, _) =>
        {
            if (DataContext is not TakeawayViewModel board) return;
            if (board.IsReady && board.Day != TakeawayViewModel.Today) await board.LoadAsync();
            foreach (var ticket in board.Active) ticket.Tick();
        };
        Loaded += (_, _) => _timer.Start();
        Unloaded += (_, _) => _timer.Stop();
    }

    private async void Retry_Click(object sender, RoutedEventArgs e)
    {
        if (DataContext is TakeawayViewModel board) await board.LoadAsync();
    }

    private void Detail_Click(object sender, RoutedEventArgs e)
    {
        if (DataContext is not TakeawayViewModel board || sender is not Button { DataContext: TakeawayTicket ticket }) return;
        TakeawayDetailsModal.ShowDetails(Window.GetWindow(this), board, ticket);
    }

    private async void Action_Click(object sender, RoutedEventArgs e)
    {
        if (DataContext is TakeawayViewModel board && sender is Button { DataContext: TakeawayTicket ticket, Tag: string action })
            await TakeawayDetailsModal.PerformAsync(Window.GetWindow(this), board, ticket, action);
    }
}
