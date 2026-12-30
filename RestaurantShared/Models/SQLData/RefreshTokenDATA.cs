using System;

namespace RestaurantShared.Models.SQLData
{
    public class RefreshTokenDATA
    {
        public int RefreshTokenID { get; set; }
        public int TaiKhoanID { get; set; }
        public string TokenHash { get; set; } = string.Empty;
        public DateTime CreatedAt { get; set; }
        public DateTime ExpiresAt { get; set; }
        public DateTime? RevokedAt { get; set; }
        public string? ReplacedByTokenHash { get; set; }
    }
}
