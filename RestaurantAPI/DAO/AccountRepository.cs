using Dapper;
using RestaurantAPI.DAO.Interface;
using RestaurantShared.Models.SQLData;

namespace RestaurantAPI.DAO
{
    public class AccountRepository(DbSession session): IAccountRepository
    {
        public async Task<bool> TryLockStaffRegistrationAsync()
        {
            const string query = @"
                DECLARE @Result int;
                EXEC @Result = sys.sp_getapplock
                    @Resource = N'RestaurantAPI.StaffRegistration',
                    @LockMode = 'Exclusive',
                    @LockOwner = 'Transaction',
                    @LockTimeout = 3000;
                SELECT @Result;";
            var result = await session.Connect.QuerySingleAsync<int>(query, transaction: session.Transaction);
            return result >= 0;
        }

        public async Task<bool> CheckUsernameExistsAsync(string username)
        {
            // Giữ khóa đến hết transaction tạo tài khoản để các yêu cầu đồng thời kiểm tra cùng một tên theo thứ tự.
            string query = "SELECT COUNT(1) FROM dbo.TAIKHOAN WITH (UPDLOCK, HOLDLOCK) WHERE TenDangNhap = @Username";
            int count = await session.Connect.ExecuteScalarAsync<int>(query, new { Username = username.Trim() }, session.Transaction);
            return count > 0;
        }

        public async Task<AccountDATA?> GetByUsernameAsync(string username)
        {
            string query = @"
                SELECT TaiKhoanID, MaTaiKhoan, NhanVienID, TenDangNhap, MatKhau, TrangThai, NgayTao
                FROM dbo.TAIKHOAN WHERE TenDangNhap = @Username";
            return await session.Connect.QueryFirstOrDefaultAsync<AccountDATA>(query, new { Username = username.Trim() }, session.Transaction);
        }

        // Schema hiện tại của TAIKHOAN chưa lưu email khôi phục.
        public Task<string?> GetEmailByUsernameAsync(string username) => Task.FromResult<string?>(null);

        public async Task<bool> UpdatePasswordHashAsync(string username, string passwordHash)
        {
            string query = "UPDATE dbo.TAIKHOAN SET MatKhau = @MatKhau WHERE TenDangNhap = @Username";
            int rows = await session.Connect.ExecuteAsync(query, new { MatKhau = passwordHash, Username = username.Trim() }, session.Transaction);
            return rows > 0;
        }

        public async Task<bool> InsertAccountAsync(int nhanVienId, string username, string passwordHash)
        {
            string query = @"
                DECLARE @NextNumber int;
                SELECT @NextNumber = COALESCE(MAX(TRY_CONVERT(int, SUBSTRING(MaTaiKhoan, 3, 8))), 0) + 1
                FROM dbo.TAIKHOAN WITH (UPDLOCK, HOLDLOCK)
                WHERE MaTaiKhoan LIKE 'TK[0-9]%' AND SUBSTRING(MaTaiKhoan, 3, 8) NOT LIKE '%[^0-9]%';

                IF @NextNumber > 99999999
                    THROW 50002, 'Account code range exhausted.', 1;

                DECLARE @NewMaTaiKhoan varchar(10) =
                    CONCAT('TK', CASE WHEN @NextNumber < 10 THEN '0' ELSE '' END, @NextNumber);

                INSERT INTO dbo.TAIKHOAN (MaTaiKhoan, NhanVienID, TenDangNhap, MatKhau, TrangThai)
                VALUES (@NewMaTaiKhoan, @NhanVienID, @Username, @MatKhau, N'Hoạt động');";

            var param = new
            {
                NhanVienID = nhanVienId,
                Username = username.Trim(),
                MatKhau = passwordHash
            };
            return (await session.Connect.ExecuteAsync(query, param, session.Transaction)) > 0;
        }
    }
}
