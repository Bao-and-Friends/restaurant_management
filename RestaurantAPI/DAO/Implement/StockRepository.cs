using Dapper;
using RestaurantAPI.DAO.Interface;
using RestaurantShared.DTOs;

namespace RestaurantAPI.DAO.Implement
{
    public class StockRepository(DbSession session) : IStockRepository
    {
        public async Task<List<IngredientDto>> GetAllIngredientsAsync()
        {
            string sql = @"
                SELECT n.NguyenLieuID, n.MaNL, n.TenNL, n.DonViTinh, n.SoLuongTon, n.DinhMucToiThieu, n.TrangThai,
                       ISNULL(b.ThayDoi, 0) AS ThayDoi
                FROM NGUYENLIEU n
                LEFT JOIN (
                    SELECT NguyenLieuID, SUM(ThayDoi) ThayDoi FROM BIENDONG_KHO
                    WHERE MaLan = (SELECT TOP 1 MaLan FROM BIENDONG_KHO ORDER BY BienDongID DESC)
                    GROUP BY NguyenLieuID
                ) b ON b.NguyenLieuID = n.NguyenLieuID
                ORDER BY n.TenNL ASC;";

            var rows = await session.Connect.QueryAsync<IngredientDto>(sql, transaction: session.Transaction);
            return rows.ToList();
        }

        public async Task<IngredientDto?> GetIngredientByIdAsync(int nguyenLieuId)
        {
            string sql = @"
                SELECT NguyenLieuID, MaNL, TenNL, DonViTinh, SoLuongTon, DinhMucToiThieu, TrangThai
                FROM NGUYENLIEU
                WHERE NguyenLieuID = @NguyenLieuID;";

            return await session.Connect.QueryFirstOrDefaultAsync<IngredientDto>(
                sql, new { NguyenLieuID = nguyenLieuId }, session.Transaction);
        }

        public async Task<(bool DuplicateCode, bool DuplicateName)> CheckConflictsAsync(string maNl, string tenNl)
        {
            int dupCode = await session.Connect.ExecuteScalarAsync<int>(
                "SELECT COUNT(1) FROM NGUYENLIEU WHERE MaNL = @MaNL",
                new { MaNL = maNl }, session.Transaction);
            int dupName = await session.Connect.ExecuteScalarAsync<int>(
                "SELECT COUNT(1) FROM NGUYENLIEU WHERE TenNL = @TenNL",
                new { TenNL = tenNl }, session.Transaction);
            return (dupCode > 0, dupName > 0);
        }

        public async Task<IngredientDto?> InsertIngredientAsync(AddIngredientRequest request, string trangThai)
        {
            string sql = @"
                INSERT INTO NGUYENLIEU (MaNL, TenNL, DonViTinh, SoLuongTon, DinhMucToiThieu, TrangThai)
                VALUES (@MaNL, @TenNL, @DonViTinh, @SoLuongTon, @DinhMucToiThieu, @TrangThai);

                DECLARE @NewId int = CAST(SCOPE_IDENTITY() AS int);
                SELECT NguyenLieuID, MaNL, TenNL, DonViTinh, SoLuongTon, DinhMucToiThieu, TrangThai
                FROM NGUYENLIEU
                WHERE NguyenLieuID = @NewId;";

            return await session.Connect.QueryFirstOrDefaultAsync<IngredientDto>(sql, new
            {
                MaNL = request.MaNL.Trim().ToUpperInvariant(),
                TenNL = request.TenNL.Trim(),
                DonViTinh = request.DonViTinh.Trim(),
                request.SoLuongTon,
                request.DinhMucToiThieu,
                TrangThai = trangThai
            }, session.Transaction);
        }

        public async Task<IngredientDto?> ImportStockAsync(int nhanVienId, StockReceiptRequest request)
        {
            string sql = @"
                DECLARE @TempCode varchar(20) = LEFT(REPLACE(CONVERT(varchar(36), NEWID()), '-', ''), 20);
                DECLARE @TongTien decimal(18, 2) = @SoLuongNhap * @DonGiaNhap;

                INSERT INTO PHIEUNHAP_KHO (MaPhieu, NhanVienID, NgayNhap, TongTien, GhiChu)
                VALUES (@TempCode, @NhanVienID, GETDATE(), @TongTien, @GhiChu);

                DECLARE @PhieuId int = CAST(SCOPE_IDENTITY() AS int);
                DECLARE @MaPhieu varchar(20) = 'PN' + FORMAT(@PhieuId, '0000', 'en-US');
                UPDATE PHIEUNHAP_KHO SET MaPhieu = @MaPhieu WHERE PhieuNhapID = @PhieuId;

                UPDATE NGUYENLIEU
                SET SoLuongTon = SoLuongTon + @SoLuongNhap,
                    TrangThai = CASE
                        WHEN (SoLuongTon + @SoLuongNhap) <= 0 THEN N'Hết hàng'
                        WHEN (SoLuongTon + @SoLuongNhap) <= DinhMucToiThieu THEN N'Cảnh báo hết'
                        ELSE N'Đủ tồn kho'
                    END
                WHERE NguyenLieuID = @NguyenLieuID;

                INSERT INTO CHITIET_NHAPKHO (PhieuNhapID, NguyenLieuID, SoLuong, DonGiaNhap)
                VALUES (@PhieuId, @NguyenLieuID, @SoLuongNhap, @DonGiaNhap);

                INSERT INTO BIENDONG_KHO (MaLan, NguyenLieuID, ThayDoi)
                VALUES (NEWID(), @NguyenLieuID, @SoLuongNhap);

                SELECT NguyenLieuID, MaNL, TenNL, DonViTinh, SoLuongTon, DinhMucToiThieu, TrangThai
                FROM NGUYENLIEU
                WHERE NguyenLieuID = @NguyenLieuID;";

            return await session.Connect.QueryFirstOrDefaultAsync<IngredientDto>(sql, new
            {
                NhanVienID = nhanVienId,
                request.NguyenLieuID,
                request.SoLuongNhap,
                request.DonGiaNhap,
                GhiChu = string.IsNullOrWhiteSpace(request.GhiChu) ? null : request.GhiChu.Trim()
            }, session.Transaction);
        }
    }
}
