using RestaurantShared.Models.SQLData;

namespace RestaurantAPI.DAO.Interface
{
    public interface IAccountRepository
    {
        Task<bool> CheckUsernameExistsAsync(string username);
        Task<(List<string> ExistingUsernames, List<string> ExistingEmails)> GetExistingConflictsAsync(
            IReadOnlyList<string> usernames,
            IReadOnlyList<string> emails);
        Task<AccountDATA?> GetByUsernameAsync(string username);
        Task<AccountDATA?> GetByIdAsync(int taiKhoanId);
        Task<string?> GetEmailByUsernameAsync(string username);
        Task<bool> UpdatePasswordHashAsync(string username, string passwordHash);
        Task<bool> IsEmailUsedByOtherAsync(string email, int excludeNhanVienId);
        Task<bool> UpdateEmailAsync(int nhanVienId, string? email);
        Task<bool> InsertAccountAsync(int nvId, string username, string passwordHash, string? email);
    }
}
