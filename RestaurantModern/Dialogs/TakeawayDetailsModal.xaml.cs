using System.Windows;
using System.Windows.Controls;
using RestaurantModern.ViewModels;

namespace RestaurantModern.Dialogs;

public partial class TakeawayDetailsModal : Window
{
    public TakeawayDetailsModal(TakeawayViewModel board)
    {
        InitializeComponent();
        DataContext = board;
        Closing += (_, e) => e.Cancel = board.IsBusy;
    }

    internal static void ShowDetails(Window owner, TakeawayViewModel board, TakeawayTicket ticket)
    {
        board.Current = ticket;
        board.MarkRead(ticket.Order.HoaDonID);
        try { new TakeawayDetailsModal(board) { Owner = owner }.ShowDialog(); }
        finally { board.Current = null; }
    }

    private async void Action_Click(object sender, RoutedEventArgs e)
    {
        if (DataContext is TakeawayViewModel { Current: { } ticket } board && sender is Button { Tag: string action })
            await PerformAsync(this, board, ticket, action);
    }

    internal static async Task PerformAsync(Window owner, TakeawayViewModel board, TakeawayTicket ticket, string action)
    {
        if (!board.CanAct) return;
        if (action == "pay")
        {
            if (owner is TakeawayDetailsModal) owner.Close();
            board.Pay(ticket);
            return;
        }

        var code = ticket.Order.MaHoaDon;
        var confirmation = action switch
        {
            "cancel" => $"Hủy đơn {code} và hoàn nguyên liệu về kho?",
            "deliver" => $"Xác nhận đã giao đơn {code} cho {ticket.Name}?",
            _ => null
        };
        if (confirmation != null && MessageBox.Show(owner, confirmation, "Đơn mang về",
            MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes) return;

        var error = await board.ChangeAsync(ticket, action);
        if (error != null)
            MessageBox.Show(owner, error, "Đơn mang về", MessageBoxButton.OK, MessageBoxImage.Warning);
        else if (owner is TakeawayDetailsModal && action is "deliver" or "cancel")
            owner.Close();
    }
}
