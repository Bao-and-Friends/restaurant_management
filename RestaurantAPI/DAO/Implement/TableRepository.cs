using Dapper;
using ErrorOr;
using Microsoft.IdentityModel.Tokens;
using RestaurantAPI.DAO.Interface;
using RestaurantShared.DTOs;
using RestaurantShared.Models.SQLData;

namespace RestaurantAPI.DAO.Implement
{
    public class TableRepository(DbSession session): ITableRepository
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
                    hd.ThoiGianRa AS CheckOut 
                FROM BAN b
                OUTER APPLY (
                    SELECT TOP 1 hd.ThoiGianVao, hd.ThoiGianRa 
                    FROM HOADON hd 
                    WHERE hd.BanID = b.BanID AND hd.TrangThai = N'Chưa thanh toán'
                    ORDER BY hd.ThoiGianVao DESC
                ) hd";

            return await session.Connect.QueryAsync<TableDATA>(query, transaction: session.Transaction);
        }

        public async Task<bool> ExistsByMaBanAsync(string maBan)
        {
            string query = "SELECT COUNT(1) FROM BAN WHERE MaBan = @MaBan";
            var count = await session.Connect.ExecuteScalarAsync<int>(query, new { MaBan = maBan.Trim() }, session.Transaction);
            return count > 0;
        }

        public async Task<bool> ExistsByTenBanAsync(string tenBan)
        {
            string query = "SELECT COUNT(1) FROM BAN WHERE TenBan = @TenBan";
            var count = await session.Connect.ExecuteScalarAsync<int>(query, new { TenBan = tenBan.Trim() }, session.Transaction);
            return count > 0;
        }

        public async Task<bool> AddTable(AddTableRequest request)
        {
            string query = @"
                DECLARE @NewMaBan VARCHAR(10) = @maban;
                IF @NewMaBan IS NULL OR RTRIM(LTRIM(@NewMaBan)) = ''
                BEGIN
                    DECLARE @SeqResult VARCHAR(10);
                    EXEC sp_executesql N'SELECT @out = ''B'' + FORMAT(NEXT VALUE FOR seq_MaBan, ''00'')', N'@out VARCHAR(10) OUTPUT', @out = @SeqResult OUTPUT;
                    SET @NewMaBan = @SeqResult;
                END

                INSERT INTO BAN(MaBan, TenBan, SucChua, TrangThai)
                VALUES (@NewMaBan, @tenban, @succhua, @trangthai);";

            var param = new
            {
                maban = request.MaBan?.Trim(),
                tenban = request.TenBan?.Trim(),
                succhua = request.SucChua,
                trangthai = "Trống"
            };
            return await session.Connect.ExecuteAsync(query, param, session.Transaction) > 0;
        }
    }
}
