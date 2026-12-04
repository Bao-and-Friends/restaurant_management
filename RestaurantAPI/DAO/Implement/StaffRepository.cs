using Dapper;
using RestaurantAPI.DAO.Interface;
using RestaurantShared.DTOs;
using RestaurantShared.Models.SQLData;

namespace RestaurantAPI.DAO.Implement
{
    public class StaffRepository(DbSession session): IStaffRepository
    {
        public async Task<IEnumerable<StaffDATA>> GetAllStaffAsync()
        {
            string query = @"
                SELECT
                    NV.NhanVienID,
                    NV.MaNV, 
                    NV.HoTen, 
                    NV.GioiTinh, 
                    NV.VaiTro, 
                    NV.NgaySinh, 
                    NV.SoDienThoai, 
                    NV.DiaChi,
                    TK.Email,
                    TK.TrangThai
                FROM NHANVIEN NV
                LEFT JOIN TAIKHOAN TK ON TK.NhanVienID = NV.NhanVienID";
            return await session.Connect.QueryAsync<StaffDATA>(query, transaction: session.Transaction);
        }

        public async Task<StaffDATA?> GetByIdAsync(int id)
        {
            string query = @"
                SELECT 
                    NV.NhanVienID, 
                    NV.MaNV, 
                    NV.HoTen, 
                    NV.GioiTinh, 
                    NV.VaiTro, 
                    NV.NgaySinh, 
                    NV.SoDienThoai, 
                    NV.DiaChi,
                    TK.Email,
                    TK.TrangThai
                FROM NHANVIEN NV
                LEFT JOIN TAIKHOAN TK ON TK.NhanVienID = NV.NhanVienID
                WHERE NV.NhanVienID = @Id";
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
                    NV.NgaySinh, 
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
                GioiTinh = gioiTinh?.Trim(),
                VaiTro = vaiTro?.Trim(),
                NgaySinh = ngaySinh?.DateTime, 
                SoDienThoai = sdt?.Trim(),
                DiaChi = diaChi?.Trim()
            };

            var result = await session.Connect.QuerySingleAsync<InsertStaffResponse>(query, param, session.Transaction);
            return (result.NhanVienID, result.MaNV);
        }
    }
}
