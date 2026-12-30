using Microsoft.Extensions.Caching.Memory;
using RestaurantAPI.Services.Interface;

namespace RestaurantAPI.Services.Implement
{
    public class MemoryAccessTokenBlacklist(IMemoryCache cache) : IAccessTokenBlacklist
    {
        private static string GetCacheKey(string jti) => $"revoked_jti:{jti}";

        public void Revoke(string jti, DateTime expiresAtUtc)
        {
            if (string.IsNullOrWhiteSpace(jti) || expiresAtUtc <= DateTime.UtcNow)
                return;

            cache.Set(GetCacheKey(jti), true, new MemoryCacheEntryOptions
            {
                AbsoluteExpiration = new DateTimeOffset(DateTime.SpecifyKind(expiresAtUtc, DateTimeKind.Utc))
            });
        }

        public bool IsRevoked(string jti)
        {
            if (string.IsNullOrWhiteSpace(jti))
                return false;

            return cache.TryGetValue(GetCacheKey(jti), out _);
        }
    }
}
