using System.Text.Json;
using Dapper;
using RestaurantAPI.DAO.Interface;
using RestaurantShared.DTOs;
using RestaurantShared.Models.SQLData;

namespace RestaurantAPI.DAO.Implement
{
    public class TableRepository(DbSession session) : ITableRepository
    {
        private const string TableSnapshotSql = @"
                SELECT 
                    b.BanID,
                    b.MaBan, 
                    b.TenBan, 
                    b.SucChua, 
                    b.TrangThai,
                    db.ThoiGianDat,
                    db.SoLuongKhach AS SoLuongKhachDat,
                    hd.ThoiGianVao AS CheckIn,
                    hd.ThoiGianRa AS CheckOut,
                    ISNULL(hd.TongTienHang + hd.PhuThu - hd.GiamGia, 0) AS TongTienTamTinh
                FROM BAN b
                OUTER APPLY (
                    SELECT TOP 1 d.ThoiGianDat, d.SoLuongKhach
                    FROM DATBAN d
                    WHERE d.BanID = b.BanID AND d.TrangThai = N'Chờ nhận' AND b.TrangThai = N'Đã Đặt'
                    ORDER BY d.ThoiGianDat, d.DatBanID
                ) db
                OUTER APPLY (
                    SELECT TOP 1 hd.ThoiGianVao, hd.ThoiGianRa, hd.TongTienHang, hd.PhuThu, hd.GiamGia
                    FROM HOADON hd 
                    WHERE hd.BanID = b.BanID AND hd.TrangThai = N'Chưa thanh toán'
                    ORDER BY hd.ThoiGianVao DESC
                ) hd";

        public async Task<IEnumerable<TableDATA>> GetAllTablesAsync()
        {
            return await session.Connect.QueryAsync<TableDATA>(TableSnapshotSql, transaction: session.Transaction);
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

        public async Task<bool> TryUpdateTableStatusAsync(int banId, string expectedStatus, string newStatus)
        {
            const string query = "UPDATE BAN SET TrangThai = @NewStatus WHERE BanID = @BanID AND TrangThai = @ExpectedStatus";
            return await session.Connect.ExecuteAsync(
                query, new { BanID = banId, ExpectedStatus = expectedStatus, NewStatus = newStatus }, session.Transaction) == 1;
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

        public async Task<(bool DuplicateName, bool DuplicateCode)> GetUpdateConflictsAsync(int banId, string tenBan, string? maBan)
        {
            int dupNameCount = await session.Connect.ExecuteScalarAsync<int>(
                "SELECT COUNT(1) FROM BAN WHERE TenBan = @TenBan AND BanID <> @BanID",
                new { TenBan = tenBan, BanID = banId },
                session.Transaction);

            int dupCodeCount = 0;
            if (!string.IsNullOrWhiteSpace(maBan))
            {
                dupCodeCount = await session.Connect.ExecuteScalarAsync<int>(
                    "SELECT COUNT(1) FROM BAN WHERE MaBan = @MaBan AND BanID <> @BanID",
                    new { MaBan = maBan, BanID = banId },
                    session.Transaction);
            }

            return (dupNameCount > 0, dupCodeCount > 0);
        }

        public async Task<TableDATA?> UpdateTableAsync(int banId, string? maBan, string tenBan, int sucChua)
        {
            string query = @"
                UPDATE BAN
                SET MaBan = COALESCE(@MaBan, MaBan),
                    TenBan = @TenBan,
                    SucChua = @SucChua
                WHERE BanID = @BanID
                  AND NOT EXISTS (SELECT 1 FROM DATBAN WHERE BanID = @BanID AND TrangThai = N'Chờ nhận'
                                  AND SoLuongKhach > @SucChua);

                IF @@ROWCOUNT = 1 " + TableSnapshotSql + " WHERE b.BanID = @BanID;";

            return await session.Connect.QueryFirstOrDefaultAsync<TableDATA>(
                query,
                new { BanID = banId, MaBan = string.IsNullOrWhiteSpace(maBan) ? null : maBan.Trim(), TenBan = tenBan.Trim(), SucChua = sucChua },
                session.Transaction);
        }

        public async Task<bool> HasTableHistoryAsync(int banId)
        {
            string query = @"
                IF OBJECT_ID(N'dbo.PHIENPHUCVU', N'U') IS NOT NULL
                BEGIN
                    DECLARE @HasLegacy bit = 0;
                    EXEC sys.sp_executesql N'
                        SELECT @HasLegacy = CASE WHEN EXISTS
                            (SELECT 1 FROM dbo.PHIENPHUCVU WHERE BanID = @BanID)
                            THEN 1 ELSE 0 END;',
                        N'@BanID int, @HasLegacy bit OUTPUT', @BanID, @HasLegacy OUTPUT;
                    IF @HasLegacy = 1
                    BEGIN
                        SELECT 1;
                        RETURN;
                    END;
                END;
                SELECT CASE
                    WHEN EXISTS (SELECT 1 FROM HOADON WHERE BanID = @BanID)
                      OR EXISTS (SELECT 1 FROM DATBAN WHERE BanID = @BanID)
                    THEN 1 ELSE 0 END;";

            return await session.Connect.ExecuteScalarAsync<int>(query, new { BanID = banId }, session.Transaction) == 1;
        }

        public async Task DeleteTableAsync(int banId)
        {
            await session.Connect.ExecuteAsync(
                "DELETE FROM BAN WHERE BanID = @BanID",
                new { BanID = banId },
                session.Transaction);
        }
    }
}
