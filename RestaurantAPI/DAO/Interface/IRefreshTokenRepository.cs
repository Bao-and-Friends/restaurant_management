using RestaurantShared.Models.SQLData;

namespace RestaurantAPI.DAO.Interface
{
    public interface IRefreshTokenRepository
    {
        Task<bool> InsertAsync(int taiKhoanId, string tokenHash, DateTime expiresAt);
        Task<RefreshTokenDATA?> GetByTokenHashAsync(string tokenHash);
        Task<bool> MarkRevokedAndReplacedAsync(int refreshTokenId, string replacedByTokenHash);
        Task<bool> RevokeByTokenHashAsync(string tokenHash);
        Task<int> RevokeAllByAccountIdAsync(int taiKhoanId);
    }
}
