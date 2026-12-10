using System.Collections.ObjectModel;
using RestaurantModern.Models;
using RestaurantModern.Services;
using RestaurantModern.ViewModels.Common;

namespace RestaurantModern.ViewModels;

public class InvoiceViewModel : ViewModelBase
{
    private readonly IApiService _api;
    private readonly Action<string, object?> _navigate;
    private readonly List<InvoiceItemModel> _allInvoices = [];

    private string _selectedFilter = "Tất cả";
    private string _searchText = string.Empty;
    private InvoiceItemModel? _selectedInvoice;

    public ObservableCollection<InvoiceItemModel> FilteredInvoices { get; } = [];

    public string SelectedFilter
    {
        get => _selectedFilter;
        set { if (SetProperty(ref _selectedFilter, value)) ApplyFilters(); }
    }

    public string SearchText
    {
        get => _searchText;
        set { if (SetProperty(ref _searchText, value)) ApplyFilters(); }
    }

    public InvoiceItemModel? SelectedInvoice
    {
        get => _selectedInvoice;
        set => SetProperty(ref _selectedInvoice, value);
    }

    public RelayCommand FilterCommand { get; }
    public RelayCommand OpenTablesCommand { get; }
    public RelayCommand ViewDetailCommand { get; }

    public InvoiceViewModel(IApiService api, Action<string, object?> navigate)
    {
        _api = api;
        _navigate = navigate;

        FilterCommand = new RelayCommand(p => { if (p is string f) SelectedFilter = f; });
        OpenTablesCommand = new RelayCommand(() => _navigate("tables", null));
        ViewDetailCommand = new RelayCommand(p =>
        {
            if (p is InvoiceItemModel inv)
            {
                var dialog = new RestaurantModern.Dialogs.InvoicePreview(inv);
                var owner = System.Windows.Application.Current.MainWindow;
                if (owner != null && owner.IsVisible) dialog.Owner = owner;
                dialog.ShowDialog();
            }
        });

        LoadDemoInvoices();
    }

    private void LoadDemoInvoices()
    {
        _allInvoices.Clear();
        _allInvoices.AddRange(DemoInvoiceData.Create());
        ApplyFilters();
    }

    private void ApplyFilters()
    {
        FilteredInvoices.Clear();
        var q = _allInvoices.AsEnumerable();
        if (SelectedFilter != "Tất cả") q = q.Where(x => x.TrangThai.Equals(SelectedFilter, StringComparison.OrdinalIgnoreCase));
        if (!string.IsNullOrWhiteSpace(SearchText))
            q = q.Where(x => x.MaHD.Contains(SearchText, StringComparison.OrdinalIgnoreCase) || x.TenBan.Contains(SearchText, StringComparison.OrdinalIgnoreCase));

        foreach (var item in q) FilteredInvoices.Add(item);
    }
}
