using Dapper;
using RestaurantAPI.DAO.Interface;
using RestaurantShared.DTOs;
using RestaurantShared.Models.SQLData;

namespace RestaurantAPI.DAO.Implement
{
    public class StaffRepository(DbSession session): IStaffRepository
    {
        private const string StaffColumns = @"
                SELECT
                    NV.NhanVienID,
                    NV.MaNV, 
                    NV.HoTen, 
                    NV.GioiTinh, 
                    NV.VaiTro, 
                    CAST(NV.NgaySinh AS datetimeoffset) AS NgaySinh,
                    NV.SoDienThoai, 
                    NV.DiaChi,
                    TK.Email,
                    NV.TrangThai ";

        public async Task<IEnumerable<StaffDATA>> GetAllStaffAsync()
        {
            const string query = StaffColumns + @"
                FROM NHANVIEN NV
                LEFT JOIN TAIKHOAN TK ON TK.NhanVienID = NV.NhanVienID";
            return await session.Connect.QueryAsync<StaffDATA>(query, transaction: session.Transaction);
        }

        public Task<StaffDATA?> GetForUpdateAsync(int id)
        {
            const string query = StaffColumns + @"
                FROM NHANVIEN NV WITH (UPDLOCK, HOLDLOCK)
                LEFT JOIN TAIKHOAN TK WITH (UPDLOCK, HOLDLOCK) ON TK.NhanVienID = NV.NhanVienID
                WHERE NV.NhanVienID = @Id";
            return session.Connect.QuerySingleOrDefaultAsync<StaffDATA>(query, new { Id = id }, session.Transaction);
        }

        public async Task<bool> UpdateStaffAsync(int id, StaffEditData data)
        {
            const string query = @"
                UPDATE NHANVIEN
                SET HoTen = @HoTen, NgaySinh = @NgaySinh, GioiTinh = @GioiTinh,
                    SoDienThoai = @SoDienThoai, DiaChi = @DiaChi,
                    VaiTro = @VaiTro, TrangThai = @TrangThai
                WHERE NhanVienID = @Id";
            var rows = await session.Connect.ExecuteAsync(query, new
            {
                Id = id, data.HoTen, NgaySinh = data.NgaySinh?.ToDateTime(TimeOnly.MinValue),
                data.GioiTinh, data.SoDienThoai, data.DiaChi, data.VaiTro, data.TrangThai
            }, session.Transaction);
            return rows == 1;
        }

        public async Task<bool> HasCurrentAccessAsync(string maNV, string role)
        {
            const string query = @"
                SELECT COUNT(1) FROM NHANVIEN NV WITH (HOLDLOCK)
                JOIN TAIKHOAN TK ON TK.NhanVienID = NV.NhanVienID
                WHERE NV.MaNV = @MaNV AND NV.VaiTro = @Role
                  AND NV.TrangThai = N'Đang làm' AND TK.TrangThai = N'Hoạt động'";
            // MaNV là varchar. Giữ đúng kiểu tham số để SQL Server có thể tra cứu theo chỉ mục.
            var code = new DbString { IsAnsi = true, Value = maNV };
            return await session.Connect.ExecuteScalarAsync<int>(query,
                new { MaNV = code, Role = role }, session.Transaction) == 1;
        }

        public async Task<StaffDATA?> GetActiveByIdAsync(int id)
        {
            string query = @"
                SELECT 
                    NV.NhanVienID, 
                    NV.MaNV, 
                    NV.HoTen, 
                    NV.GioiTinh, 
                    NV.VaiTro, 
                    CAST(NV.NgaySinh AS datetimeoffset) AS NgaySinh,
                    NV.SoDienThoai, 
                    NV.DiaChi,
                    TK.Email,
                    TK.TrangThai
                FROM NHANVIEN NV
                LEFT JOIN TAIKHOAN TK ON TK.NhanVienID = NV.NhanVienID
                WHERE NV.NhanVienID = @Id AND NV.TrangThai = N'Đang làm'";
            return await session.Connect.QueryFirstOrDefaultAsync<StaffDATA>(query, new { Id = id }, session.Transaction);
        }

        public async Task<StaffDATA?> GetByMaNVAsync(string maNV)
        {
            string query = @"
                SELECT 
                    NV.NhanVienID, 
                    NV.MaNV, 
                    NV.HoTen, 
                    NV.GioiTinh, 
                    NV.VaiTro, 
                    CAST(NV.NgaySinh AS datetimeoffset) AS NgaySinh,
                    NV.SoDienThoai, 
                    NV.DiaChi,
                    TK.Email,
                    TK.TrangThai
                FROM NHANVIEN NV
                LEFT JOIN TAIKHOAN TK ON TK.NhanVienID = NV.NhanVienID
                WHERE NV.MaNV = @MaNV";
            return await session.Connect.QueryFirstOrDefaultAsync<StaffDATA>(query, new { MaNV = maNV.Trim() }, session.Transaction);
        }


        public async Task<List<string>> GetExistingPhoneConflictsAsync(IReadOnlyList<string> phones)
        {
            if (phones.Count == 0)
                return [];

            string query = "SELECT SoDienThoai FROM NHANVIEN WHERE SoDienThoai IN @Phones";
            var existing = await session.Connect.QueryAsync<string>(
                query, new { Phones = phones }, session.Transaction);
            return existing.ToList();
        }

        public async Task<bool> IsPhoneUsedByOtherAsync(string phone, int excludeNhanVienId)
        {
            string query = "SELECT COUNT(1) FROM NHANVIEN WHERE SoDienThoai = @Phone AND NhanVienID <> @ExcludeId";
            int count = await session.Connect.ExecuteScalarAsync<int>(
                query, new { Phone = phone.Trim(), ExcludeId = excludeNhanVienId }, session.Transaction);
            return count > 0;
        }

        public async Task<bool> UpdateProfileAsync(int nhanVienId, string hoTen, string? gioiTinh, string? sdt, string? diaChi)
        {
            string query = @"
                UPDATE NHANVIEN
                SET HoTen = @HoTen,
                    GioiTinh = COALESCE(@GioiTinh, GioiTinh),
                    SoDienThoai = @SoDienThoai,
                    DiaChi = @DiaChi
                WHERE NhanVienID = @NhanVienID";

            int rows = await session.Connect.ExecuteAsync(query, new
            {
                NhanVienID = nhanVienId,
                HoTen = hoTen.Trim(),
                GioiTinh = string.IsNullOrWhiteSpace(gioiTinh) ? null : gioiTinh.Trim(),
                SoDienThoai = string.IsNullOrWhiteSpace(sdt) ? null : sdt.Trim(),
                DiaChi = string.IsNullOrWhiteSpace(diaChi) ? null : diaChi.Trim()
            }, session.Transaction);

            return rows > 0;
        }

        public async Task<(int Id, string MaNV)> InsertAsync(string hoTen, string gioiTinh, string vaiTro,
            DateTimeOffset? ngaySinh, string? sdt, string? diaChi)
        {
            string query = @"
        DECLARE @NewMaNV VARCHAR(20) = 'NV' + FORMAT(NEXT VALUE FOR seq_MaNV, '0000');

        INSERT INTO NHANVIEN (MaNV, HoTen, GioiTinh, VaiTro, NgaySinh, SoDienThoai, DiaChi)
        OUTPUT INSERTED.NhanVienID, INSERTED.MaNV
        VALUES (@NewMaNV, @HoTen, @GioiTinh, @VaiTro, @NgaySinh, @SoDienThoai, @DiaChi);";

            var param = new
            {
                HoTen = hoTen.Trim(),
                GioiTinh = string.IsNullOrWhiteSpace(gioiTinh) ? null : gioiTinh.Trim(),
                VaiTro = vaiTro?.Trim(),
                NgaySinh = ngaySinh?.Date,
                SoDienThoai = sdt?.Trim(),
                DiaChi = diaChi?.Trim()
            };

            var result = await session.Connect.QuerySingleAsync<InsertStaffResponse>(query, param, session.Transaction);
            return (result.NhanVienID, result.MaNV);
        }
    }
}
