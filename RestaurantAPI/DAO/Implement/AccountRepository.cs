using Dapper;
using RestaurantAPI.DAO.Interface;
using RestaurantShared.Models.SQLData;

namespace RestaurantAPI.DAO.Implement
{
    public class AccountRepository(DbSession session): IAccountRepository
    {
        public async Task<bool> CheckUsernameExistsAsync(string username)
        {
            string query = "SELECT COUNT(1) FROM TAIKHOAN WHERE TenDangNhap = @Username";
            int count = await session.Connect.ExecuteScalarAsync<int>(query, new { Username = username.Trim() }, session.Transaction);
            return count > 0;
        }

        public async Task<(List<string> ExistingUsernames, List<string> ExistingEmails)> GetExistingConflictsAsync(
            IReadOnlyList<string> usernames,
            IReadOnlyList<string> emails)
        {
            var existingUsernames = new List<string>();
            var existingEmails = new List<string>();

            if (usernames.Count > 0)
            {
                string sqlUser = "SELECT TenDangNhap FROM TAIKHOAN WHERE TenDangNhap IN @Usernames";
                existingUsernames = (await session.Connect.QueryAsync<string>(
                    sqlUser, new { Usernames = usernames }, session.Transaction)).ToList();
            }

            if (emails.Count > 0)
            {
                string sqlEmail = "SELECT Email FROM TAIKHOAN WHERE Email IN @Emails";
                existingEmails = (await session.Connect.QueryAsync<string>(
                    sqlEmail, new { Emails = emails }, session.Transaction)).ToList();
            }

            return (existingUsernames, existingEmails);
        }

        public async Task<AccountDATA?> GetByUsernameAsync(string username)
        {
            string query = "SELECT TaiKhoanID, NhanVienID, TenDangNhap, MatKhau,Email, TrangThai, NgayTao FROM TAIKHOAN WHERE TenDangNhap = @Username";
            return await session.Connect.QueryFirstOrDefaultAsync<AccountDATA>(query, new { Username = username.Trim() }, session.Transaction);
        }

        public async Task<AccountDATA?> GetByIdAsync(int taiKhoanId)
        {
            string query = "SELECT TaiKhoanID, NhanVienID, TenDangNhap, MatKhau, Email, TrangThai, NgayTao FROM TAIKHOAN WHERE TaiKhoanID = @TaiKhoanID";
            return await session.Connect.QueryFirstOrDefaultAsync<AccountDATA>(query, new { TaiKhoanID = taiKhoanId }, session.Transaction);
        }

        public async Task<string?> GetEmailByUsernameAsync(string username)
        {
            string query = "SELECT Email FROM TAIKHOAN WHERE TenDangNhap = @Username";
            return await session.Connect.ExecuteScalarAsync<string>(query, new { Username = username.Trim() }, session.Transaction);
        }

        public async Task<bool> UpdatePasswordHashAsync(string username, string passwordHash)
        {
            string query = "UPDATE TAIKHOAN SET MatKhau = @MatKhau WHERE TenDangNhap = @Username";
            int rows = await session.Connect.ExecuteAsync(query, new { MatKhau = passwordHash, Username = username.Trim() }, session.Transaction);
            return rows > 0;
        }

        public async Task<bool> IsEmailUsedByOtherAsync(string email, int excludeNhanVienId)
        {
            string query = "SELECT COUNT(1) FROM TAIKHOAN WHERE Email = @Email AND NhanVienID <> @ExcludeId";
            int count = await session.Connect.ExecuteScalarAsync<int>(
                query, new { Email = email.Trim(), ExcludeId = excludeNhanVienId }, session.Transaction);
            return count > 0;
        }

        public async Task<bool> UpdateEmailAsync(int nhanVienId, string? email)
        {
            string query = "UPDATE TAIKHOAN SET Email = @Email WHERE NhanVienID = @NhanVienID";
            int rows = await session.Connect.ExecuteAsync(query, new
            {
                NhanVienID = nhanVienId,
                Email = string.IsNullOrWhiteSpace(email) ? null : email.Trim()
            }, session.Transaction);
            return rows > 0;
        }

        public async Task<bool> InsertAccountAsync(int nvId, string username, string passwordHash, string? email)
        {
            string query = @"
        INSERT INTO TAIKHOAN (NhanVienID, TenDangNhap, MatKhau, Email, TrangThai)
        VALUES (@NVId, @Username, @MatKhau, @Email, N'Hoạt động')";

            var param = new
            {
                NVId = nvId,
                Username = username.Trim(),
                MatKhau = passwordHash,
                Email = email?.Trim()
            };
            return (await session.Connect.ExecuteAsync(query, param, session.Transaction)) > 0;
        }
    }
}
