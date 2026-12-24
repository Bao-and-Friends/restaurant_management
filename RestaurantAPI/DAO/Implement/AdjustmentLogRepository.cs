using Dapper;
using System.Text.Json;
using System.Text.Json.Serialization;
using RestaurantShared.DTOs;
using RestaurantAPI.DAO.Interface;

namespace RestaurantAPI.DAO.Implement
{
    public class AdjustmentLogRepository(DbSession session) : IAdjustmentLogRepository
    {
        public async Task InsertAdjustmentLogAsync(
            int hoaDonId, int nhanVienId, string hanhDong, string? noiDungCu, string? noiDungMoi, string? lyDo)
        {
            string query = @"
                INSERT INTO LICHSU_DIEUCHINH (HoaDonID, NhanVienID, ThoiGian, HanhDong, NoiDungCu, NoiDungMoi, LyDo)
                VALUES (@HoaDonID, @NhanVienID, GETDATE(), @HanhDong, @NoiDungCu, @NoiDungMoi, @LyDo)";
            await session.Connect.ExecuteAsync(
                query,
                new
                {
                    HoaDonID = hoaDonId,
                    NhanVienID = nhanVienId,
                    HanhDong = hanhDong,
                    NoiDungCu = noiDungCu,
                    NoiDungMoi = noiDungMoi,
                    LyDo = lyDo
                },
                session.Transaction);
        }

        public Task<OrderNotice> RecordOrderAsync(int hoaDonId, int staffId, string action, OrderChange change, string? reason = null)
            => session.Connect.QuerySingleAsync<OrderNotice>(@"
                -- Hủy hết món đưa tạm tính về 0 nhưng vẫn là cùng một phiên bàn.
                IF @action = N'Gọi món lần đầu' AND EXISTS
                    (SELECT 1 FROM dbo.LICHSU_DIEUCHINH WHERE HoaDonID = @hoaDonId)
                    SET @action = N'Gọi thêm món';
                INSERT INTO dbo.LICHSU_DIEUCHINH (HoaDonID, NhanVienID, ThoiGian, HanhDong, NoiDungMoi, LyDo)
                OUTPUT INSERTED.LichSuID, INSERTED.HoaDonID, INSERTED.ThoiGian, @TenBan AS TenBan
                VALUES (@hoaDonId, @staffId, DATEADD(hour, 7, SYSUTCDATETIME()), @action, @data, @reason)",
                new { hoaDonId, staffId, action, change.TenBan, data = JsonSerializer.Serialize(change), reason }, session.Transaction);

        private sealed class LogRow : OrderHistoryDto
        {
            [JsonIgnore] public string? NoiDungCu { get; init; }
            [JsonIgnore] public string? NoiDungMoi { get; init; }
        }

        public async Task<IEnumerable<OrderHistoryDto>> GetHistoryAsync(int hoaDonId)
        {
            var rows = await session.Connect.QueryAsync<LogRow>(@"
                SELECT l.LichSuID, h.MaHoaDon, n.HoTen, l.ThoiGian, l.HanhDong, l.NoiDungCu, l.NoiDungMoi, l.LyDo
                FROM dbo.LICHSU_DIEUCHINH l
                JOIN dbo.HOADON h ON h.HoaDonID = l.HoaDonID
                JOIN dbo.NHANVIEN n ON n.NhanVienID = l.NhanVienID
                WHERE l.HoaDonID = @hoaDonId ORDER BY l.LichSuID DESC", new { hoaDonId }, session.Transaction);
            foreach (var row in rows)
            {
                if (row.NoiDungMoi?.StartsWith('{') == true)
                {
                    try { row.Change = JsonSerializer.Deserialize<OrderChange>(row.NoiDungMoi); }
                    catch (JsonException) { row.Change = null; }
                }
                if (row.Change?.Lines == null)
                {
                    row.Change = null;
                    row.LegacyText = string.Join(" → ", new[] { row.NoiDungCu, row.NoiDungMoi }.Where(x => !string.IsNullOrEmpty(x)));
                }
            }
            return rows;
        }

        // Chỉ đưa các lượt gọi mới vào chuông. Các lần giảm, hủy vẫn thuộc lịch sử.
        private const string NoticeFilter = @"l.HanhDong IN (N'Gọi món lần đầu', N'Gọi thêm món', N'Tăng số lượng món')
            AND ISJSON(l.NoiDungMoi) = 1";

        public Task<IEnumerable<OrderNotice>> GetNotificationsAsync(int staffId)
            => session.Connect.QueryAsync<OrderNotice>($@"
                SELECT l.LichSuID, l.HoaDonID, l.ThoiGian,
                       JSON_VALUE(CASE WHEN ISJSON(l.NoiDungMoi) = 1 THEN l.NoiDungMoi END, '$.TenBan') AS TenBan,
                       CAST(CASE WHEN r.LichSuID IS NULL THEN 0 ELSE 1 END AS bit) AS IsRead
                FROM dbo.LICHSU_DIEUCHINH l
                LEFT JOIN dbo.THONGBAO_DADOC r ON r.LichSuID = l.LichSuID AND r.NhanVienID = @staffId
                WHERE {NoticeFilter} ORDER BY l.LichSuID DESC", new { staffId }, session.Transaction);

        public Task<bool> MarkReadAsync(int staffId, int id)
            => session.Connect.QuerySingleAsync<bool>($@"
                IF NOT EXISTS (SELECT 1 FROM dbo.LICHSU_DIEUCHINH l WHERE l.LichSuID = @id AND {NoticeFilter})
                    SELECT 0;
                ELSE BEGIN
                    INSERT INTO dbo.THONGBAO_DADOC (NhanVienID, LichSuID)
                    SELECT @staffId, @id WHERE NOT EXISTS (
                        SELECT 1 FROM dbo.THONGBAO_DADOC WITH (UPDLOCK,HOLDLOCK)
                        WHERE NhanVienID = @staffId AND LichSuID = @id);
                    SELECT 1;
                END", new { staffId, id }, session.Transaction);

    }
}
