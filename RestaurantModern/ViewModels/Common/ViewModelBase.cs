using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Net.Http;
using System.Windows.Input;

namespace RestaurantModern.ViewModels.Common;

public abstract class ViewModelBase : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    protected bool SetProperty<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return false;
        field = value;
        OnPropertyChanged(propertyName);
        return true;
    }

    protected bool SetBusy(ref bool field, bool value, [CallerMemberName] string? propertyName = null)
    {
        if (!SetProperty(ref field, value, propertyName)) return false;
        CommandManager.InvalidateRequerySuggested();
        return true;
    }

    internal static string GetRequestError(Exception error) => error switch
    {
        OperationCanceledException => "Yêu cầu quá thời gian chờ. Vui lòng thử lại sau khi kiểm tra kết quả.",
        HttpRequestException => "Không thể kết nối đến máy chủ. Vui lòng kiểm tra kết nối.",
        _ => "Không thể hoàn thành thao tác. Vui lòng thử lại."
    };

    protected void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}
