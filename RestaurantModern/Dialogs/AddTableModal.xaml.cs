using System.Windows;
using System.Windows.Controls;
using RestaurantModern.Models;

namespace RestaurantModern.Dialogs;

public partial class AddTableModal : Window
{
    private readonly TableItem? _editingTable;
    public TableItem? ResultTable { get; private set; }

    public AddTableModal()
    {
        InitializeComponent();
    }

    public AddTableModal(TableItem editTable) : this()
    {
        _editingTable = editTable;
        TxtTitle.Text = "Chỉnh sửa bàn ăn";
        TxtSubtitle.Text = $"Cập nhật thông tin cho {editTable.TenBan} ({editTable.MaBan}).";
        BtnSave.Content = "Lưu thay đổi";

        TxtTenBan.Text = editTable.TenBan;
        TxtMaBan.Text = editTable.MaBan;

        for (int i = 0; i < CmbSucChua.Items.Count; i++)
        {
            if (CmbSucChua.Items[i] is ComboBoxItem item &&
                item.Content?.ToString()?.StartsWith(editTable.SucChua.ToString()) == true)
            {
                CmbSucChua.SelectedIndex = i;
                break;
            }
        }
    }

    private void Close_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(TxtTenBan.Text))
        {
            MessageBox.Show("Vui lòng nhập tên bàn.", "Thông báo", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        var sucChuaStr = (CmbSucChua.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "4 chỗ";
        int sucChua = 4;
        if (sucChuaStr.StartsWith("2")) sucChua = 2;
        else if (sucChuaStr.StartsWith("6")) sucChua = 6;
        else if (sucChuaStr.StartsWith("8")) sucChua = 8;
        else if (sucChuaStr.StartsWith("10")) sucChua = 10;

        var khuVuc = (CmbKhuVuc.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "Tầng 1";
        var maBanInput = TxtMaBan.Text?.Trim();

        ResultTable = new TableItem
        {
            BanID = _editingTable?.BanID ?? 0,
            MaBan = string.IsNullOrWhiteSpace(maBanInput) ? (_editingTable?.MaBan ?? string.Empty) : maBanInput,
            TenBan = TxtTenBan.Text.Trim(),
            SucChua = sucChua,
            KhuVuc = khuVuc,
            TrangThai = _editingTable?.TrangThai ?? "Trống",
            CheckIn = _editingTable?.CheckIn,
            TongTienTamTinh = _editingTable?.TongTienTamTinh ?? 0
        };

        DialogResult = true;
        Close();
    }
}
