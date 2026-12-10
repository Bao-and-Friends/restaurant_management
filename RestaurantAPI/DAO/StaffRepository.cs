using Dapper;
using RestaurantAPI.DAO.Interface;
using RestaurantShared.DTOs;
using RestaurantShared.Models.SQLData;

namespace RestaurantAPI.DAO
{
    public class StaffRepository(DbSession session): IStaffRepository
    {
        private const string StaffDetailsQuery = @"
            SELECT NhanVienID AS Id, MaNV, HoTen, GioiTinh, VaiTro,
                   CAST(NgaySinh AS datetimeoffset) AS NgaySinh, SoDienThoai, DiaChi, TrangThai
            FROM dbo.NHANVIEN";

        public async Task<IEnumerable<StaffListItem>> GetListNVAsync()
        {
            string query = @"
                SELECT
                    NV.MaNV,
                    NV.HoTen,
                    CAST(NULL AS nvarchar(254)) AS Email,
                    NULLIF(TRIM(NV.SoDienThoai), '') AS SoDienThoai,
                    TRIM(NV.VaiTro) AS VaiTro,
                    NULLIF(TRIM(NV.TrangThai), '') AS TrangThai
                FROM dbo.NHANVIEN NV
                ORDER BY NV.MaNV";
            return await session.Connect.QueryAsync<StaffListItem>(query, transaction: session.Transaction);
        }

        public async Task<StaffDATA?> GetByIdAsync(int id)
        {
            string query = StaffDetailsQuery + " WHERE NhanVienID = @Id";
            return await session.Connect.QueryFirstOrDefaultAsync<StaffDATA>(query, new { Id = id }, session.Transaction);
        }

        public async Task<StaffDATA?> GetByMaNVAsync(string maNV)
        {
            string query = StaffDetailsQuery + " WHERE MaNV = @MaNV";
            return await session.Connect.QueryFirstOrDefaultAsync<StaffDATA>(query, new { MaNV = maNV.Trim() }, session.Transaction);
        }

        private record InsertStaffResult(int Id, string MaNV);

        public async Task<(int Id, string MaNV)> InsertAsync(string hoTen, string gioiTinh, string vaiTro,
            DateTimeOffset? ngaySinh, string? sdt, string? diaChi)
        {
            string query = @"
                DECLARE @NextNumber int;
                SELECT @NextNumber = COALESCE(MAX(TRY_CONVERT(int, SUBSTRING(MaNV, 3, 8))), 0) + 1
                FROM dbo.NHANVIEN WITH (UPDLOCK, HOLDLOCK)
                WHERE MaNV LIKE 'NV[0-9]%' AND SUBSTRING(MaNV, 3, 8) NOT LIKE '%[^0-9]%';

                IF @NextNumber > 99999999
                    THROW 50001, 'Employee code range exhausted.', 1;

                DECLARE @NewMaNV varchar(10) =
                    CONCAT('NV', CASE WHEN @NextNumber < 10 THEN '0' ELSE '' END, @NextNumber);

                INSERT INTO dbo.NHANVIEN (MaNV, HoTen, GioiTinh, VaiTro, NgaySinh, SoDienThoai, DiaChi, TrangThai)
                OUTPUT INSERTED.NhanVienID AS Id, INSERTED.MaNV
                VALUES (@NewMaNV, @HoTen, @GioiTinh, @VaiTro, @NgaySinh, @SoDienThoai, @DiaChi, N'Đang làm');";

            var param = new
            {
                HoTen = hoTen.Trim(),
                GioiTinh = gioiTinh?.Trim(),
                VaiTro = vaiTro?.Trim(),
                NgaySinh = ngaySinh?.Date,
                SoDienThoai = sdt?.Trim(),
                DiaChi = diaChi?.Trim()
            };

            var result = await session.Connect.QuerySingleAsync<InsertStaffResult>(query, param, session.Transaction);
            return (result.Id, result.MaNV);
        }
    }
}
