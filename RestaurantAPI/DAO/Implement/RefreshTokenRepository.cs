using Dapper;
using RestaurantAPI.DAO.Interface;
using RestaurantShared.Models.SQLData;

namespace RestaurantAPI.DAO.Implement
{
    public class RefreshTokenRepository(DbSession session) : IRefreshTokenRepository
    {
        public async Task<bool> InsertAsync(int taiKhoanId, string tokenHash, DateTime expiresAt)
        {
            const string query = @"
                INSERT INTO dbo.REFRESH_TOKENS (TaiKhoanID, TokenHash, ExpiresAt)
                VALUES (@TaiKhoanID, @TokenHash, @ExpiresAt)";

            int rows = await session.Connect.ExecuteAsync(query, new
            {
                TaiKhoanID = taiKhoanId,
                TokenHash = tokenHash,
                ExpiresAt = expiresAt
            }, session.Transaction);
            return rows > 0;
        }

        public async Task<RefreshTokenDATA?> GetByTokenHashAsync(string tokenHash)
        {
            const string query = @"
                SELECT RefreshTokenID, TaiKhoanID, TokenHash, CreatedAt, ExpiresAt, RevokedAt, ReplacedByTokenHash
                FROM dbo.REFRESH_TOKENS
                WHERE TokenHash = @TokenHash";

            return await session.Connect.QueryFirstOrDefaultAsync<RefreshTokenDATA>(
                query, new { TokenHash = tokenHash }, session.Transaction);
        }

        public async Task<bool> MarkRevokedAndReplacedAsync(int refreshTokenId, string replacedByTokenHash)
        {
            const string query = @"
                UPDATE dbo.REFRESH_TOKENS
                SET RevokedAt = SYSUTCDATETIME(),
                    ReplacedByTokenHash = @ReplacedByTokenHash
                WHERE RefreshTokenID = @RefreshTokenID
                  AND RevokedAt IS NULL";

            int rows = await session.Connect.ExecuteAsync(query, new
            {
                RefreshTokenID = refreshTokenId,
                ReplacedByTokenHash = replacedByTokenHash
            }, session.Transaction);
            return rows > 0;
        }

        public async Task<bool> RevokeByTokenHashAsync(string tokenHash)
        {
            const string query = @"
                UPDATE dbo.REFRESH_TOKENS
                SET RevokedAt = SYSUTCDATETIME()
                WHERE TokenHash = @TokenHash
                  AND RevokedAt IS NULL";

            int rows = await session.Connect.ExecuteAsync(query, new { TokenHash = tokenHash }, session.Transaction);
            return rows > 0;
        }

        public async Task<int> RevokeAllByAccountIdAsync(int taiKhoanId)
        {
            const string query = @"
                UPDATE dbo.REFRESH_TOKENS
                SET RevokedAt = SYSUTCDATETIME()
                WHERE TaiKhoanID = @TaiKhoanID
                  AND RevokedAt IS NULL";

            return await session.Connect.ExecuteAsync(query, new { TaiKhoanID = taiKhoanId }, session.Transaction);
        }
    }
}
