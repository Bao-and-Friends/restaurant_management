namespace RestaurantAPI.Services.Interface
{
    public interface IAccessTokenBlacklist
    {
        void Revoke(string jti, DateTime expiresAtUtc);
        bool IsRevoked(string jti);
    }
}
