using System.Globalization;
using System.Windows;
using RestaurantModern.Models;
using RestaurantModern.ViewModels.Common;
using RestaurantShared.DTOs;

namespace RestaurantModern.Dialogs;

public partial class ReserveTableModal : Window
{
    public AsyncRelayCommand ConfirmCommand { get; }

    public ReserveTableModal(TableItem table, Func<ReserveTableRequest, Task<ApiResponse>> reserve)
    {
        InitializeComponent();
        Heading.Text = $"Đặt {table.TenBan}";
        Capacity.Text = $"Tối đa {table.SucChua} khách";
        var arrival = DateTime.Now.AddHours(1);
        ArrivalDate.DisplayDateStart = DateTime.Today;
        ArrivalDate.SelectedDate = arrival.Date;
        ArrivalTime.Text = arrival.ToString("HH:mm", CultureInfo.InvariantCulture);
        Party.ItemsSource = Enumerable.Range(1, table.SucChua);
        Party.SelectedItem = Math.Min(2, table.SucChua);
        Loaded += (_, _) => Guest.Focus();

        bool confirmed = false;
        ConfirmCommand = new AsyncRelayCommand(async () =>
        {
            if (ArrivalDate.SelectedDate is not DateTime day ||
                !TimeOnly.TryParseExact(ArrivalTime.Text.Trim(), "H:mm", CultureInfo.InvariantCulture,
                    DateTimeStyles.None, out var time))
            {
                ErrorText.Text = "Vui lòng chọn ngày và nhập giờ đến theo dạng HH:mm.";
                return;
            }

            var request = new ReserveTableRequest(Guest.Text.Trim(), Phone.Text.Trim(),
                Party.SelectedItem is int size ? size : 0, new DateTimeOffset(day.Date.Add(time.ToTimeSpan())));
            if (request.Validate(table.SucChua) is { } error)
            {
                ErrorText.Text = error;
                return;
            }

            Fields.IsEnabled = false;
            ErrorText.Text = "";
            try
            {
                var result = await reserve(request);
                if (!result.IsSuccess)
                {
                    ErrorText.Text = result.Message ?? "Không thể đặt bàn.";
                    return;
                }
                confirmed = true;
                DialogResult = true;
            }
            finally
            {
                Fields.IsEnabled = true;
            }
        });
        DataContext = this;
        Closing += (_, args) => args.Cancel = ConfirmCommand.IsExecuting && !confirmed;
    }
}
