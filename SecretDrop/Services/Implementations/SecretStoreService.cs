using Microsoft.Extensions.Caching.Memory;
using SecretDrop.Services.Interfaces;

namespace SecretDrop.Services.Implementations
{
    /// <summary>
    /// In-memory хранилище зашифрованных данных с однократным чтением (write-once read-once).
    /// </summary>
    public class SecretStoreService : ISecretStore
    {
        private readonly IMemoryCache _cache;

        /// <summary>
        /// Внедряет кэш для хранения секретов.
        /// </summary>
        public SecretStoreService(IMemoryCache cache)
        {
            _cache = cache;
        }

        /// <inheritdoc />
        public Task<string> SaveSecretAsync(string encryptedData, TimeSpan ttl)
        {
            var id = Guid.NewGuid().ToString("N");
            _cache.Set(id, encryptedData, new MemoryCacheEntryOptions()
                .SetAbsoluteExpiration(ttl)
                .SetSize(1));
            return Task.FromResult(id);
        }

        /// <inheritdoc />
        public Task<string?> GetAndBurnAsync(string id)
        {
            if (_cache.TryGetValue(id, out string? data))
            {
                _cache.Remove(id);
                return Task.FromResult(data);
            }
            return Task.FromResult<string?>(null);
        }
    }
}