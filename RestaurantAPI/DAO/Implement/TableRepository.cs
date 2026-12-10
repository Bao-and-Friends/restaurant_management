using System.Text.Json;
using Dapper;
using RestaurantAPI.DAO.Interface;
using RestaurantShared.DTOs;
using RestaurantShared.Models.SQLData;

namespace RestaurantAPI.DAO.Implement
{
    public class TableRepository(DbSession session) : ITableRepository
    {
        public async Task<IEnumerable<TableDATA>> GetAllTablesAsync()
        {
            string query = @"
                SELECT 
                    b.BanID,
                    b.MaBan, 
                    b.TenBan, 
                    b.SucChua, 
                    b.TrangThai,
                    hd.ThoiGianVao AS CheckIn,
                    hd.ThoiGianRa AS CheckOut,
                    ISNULL(hd.TongThanhToan, 0) AS TongTienTamTinh
                FROM BAN b
                OUTER APPLY (
                    SELECT TOP 1 hd.ThoiGianVao, hd.ThoiGianRa, hd.TongThanhToan
                    FROM HOADON hd 
                    WHERE hd.BanID = b.BanID AND hd.TrangThai = N'Chưa thanh toán'
                    ORDER BY hd.ThoiGianVao DESC
                ) hd";

            return await session.Connect.QueryAsync<TableDATA>(query, transaction: session.Transaction);
        }

        public async Task<TableDATA?> GetTableByIdAsync(int banId)
        {
            string query = "SELECT BanID, MaBan, TenBan, SucChua, TrangThai FROM BAN WHERE BanID = @BanID";
            return await session.Connect.QueryFirstOrDefaultAsync<TableDATA>(
                query, new { BanID = banId }, session.Transaction);
        }

        public async Task UpdateTableStatusAsync(int banId, string trangThai)
        {
            string query = "UPDATE BAN SET TrangThai = @TrangThai WHERE BanID = @BanID";
            await session.Connect.ExecuteAsync(
                query, new { BanID = banId, TrangThai = trangThai }, session.Transaction);
        }


        public async Task<(List<string> ExistingTenBans, List<string> ExistingMaBans)> GetExistingConflictsAsync(IReadOnlyList<string> tenBans,IReadOnlyList<string> maBans)
        {
            var existingTenBans = new List<string>();
            var existingMaBans = new List<string>();

            if (tenBans.Count > 0)
            {
                string sqlTen = "SELECT TenBan FROM BAN WHERE TenBan IN @TenBans";
                existingTenBans = (await session.Connect.QueryAsync<string>(
                    sqlTen, new { TenBans = tenBans }, session.Transaction)).ToList();
            }

            if (maBans.Count > 0)
            {
                string sqlMa = "SELECT MaBan FROM BAN WHERE MaBan IN @MaBans";
                existingMaBans = (await session.Connect.QueryAsync<string>(
                    sqlMa, new { MaBans = maBans }, session.Transaction)).ToList();
            }

            return (existingTenBans, existingMaBans);
        }

        public async Task<List<TableDATA>> AddTablesAsync(IReadOnlyList<AddTableRequest> requests)
        {
            if (requests.Count == 0)
                return [];

            var payload = requests.Select(r => new
            {
                MaBan = string.IsNullOrWhiteSpace(r.MaBan) ? null : r.MaBan.Trim(),
                TenBan = r.TenBan.Trim(),
                SucChua = r.SucChua
            });

            string jsonData = JsonSerializer.Serialize(payload);

            string query = @"
                DECLARE @Inserted TABLE (
                    BanID INT,
                    MaBan VARCHAR(10),
                    TenBan NVARCHAR(50),
                    SucChua INT,
                    TrangThai NVARCHAR(30)
                );

                INSERT INTO BAN (MaBan, TenBan, SucChua, TrangThai)
                OUTPUT INSERTED.BanID, INSERTED.MaBan, INSERTED.TenBan, INSERTED.SucChua, INSERTED.TrangThai
                INTO @Inserted
                SELECT j.MaBan, j.TenBan, j.SucChua, N'Trống'
                FROM OPENJSON(@JsonData)
                WITH (
                    MaBan   VARCHAR(10)  '$.MaBan',
                    TenBan  NVARCHAR(50) '$.TenBan',
                    SucChua INT          '$.SucChua'
                ) AS j
                WHERE j.MaBan IS NOT NULL;

                INSERT INTO BAN (MaBan, TenBan, SucChua, TrangThai)
                OUTPUT INSERTED.BanID, INSERTED.MaBan, INSERTED.TenBan, INSERTED.SucChua, INSERTED.TrangThai
                INTO @Inserted
                SELECT 'B' + FORMAT(NEXT VALUE FOR seq_MaBan, '00'), j.TenBan, j.SucChua, N'Trống'
                FROM OPENJSON(@JsonData)
                WITH (
                    MaBan   VARCHAR(10)  '$.MaBan',
                    TenBan  NVARCHAR(50) '$.TenBan',
                    SucChua INT          '$.SucChua'
                ) AS j
                WHERE j.MaBan IS NULL;

                SELECT BanID, MaBan, TenBan, SucChua, TrangThai FROM @Inserted;";

            var inserted = await session.Connect.QueryAsync<TableDATA>(
                query,
                new { JsonData = jsonData },
                session.Transaction);

            return inserted.ToList();
        }

    }
}
