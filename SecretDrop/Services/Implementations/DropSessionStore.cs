using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Caching.Memory;
using SecretDrop.Models;
using SecretDrop.Services.Interfaces;

namespace SecretDrop.Services.Implementations
{
    public class DropSessionStore : IDropSessionStore
    {
        private readonly IMemoryCache _cache;
        private readonly object _sessionLock = new();
        private readonly TimeSpan _ttl = TimeSpan.FromMinutes(10);

        public DropSessionStore(IMemoryCache cache) => _cache = cache;

        private static bool IsValidSessionId(string? id) =>
            !string.IsNullOrEmpty(id) && Guid.TryParseExact(id, "N", out _);

        public (string Id, string CreatorToken) CreateSession(string publicKeyJson)
        {
            var id = Guid.NewGuid().ToString("N"); // 128 бит
            var creatorToken = Convert.ToHexString(RandomNumberGenerator.GetBytes(32)).ToLowerInvariant(); // 256 бит

            var session = new DropSessionData
            {
                PublicKeyJson = publicKeyJson,
                CreatorToken = creatorToken,
                IsCompleted = false
            };

            lock (_sessionLock)
            {
                _cache.Set(id, session, new MemoryCacheEntryOptions()
                    .SetAbsoluteExpiration(_ttl)
                    .SetSize(1));
            }

            return (id, creatorToken);
        }

        public DropSessionData? GetSession(string id)
        {
            if (!IsValidSessionId(id)) return null;

            lock (_sessionLock)
            {
                _cache.TryGetValue(id, out DropSessionData? session);
                return session;
            }
        }

        public DropSessionData? GetSessionForCreator(string id, string? creatorToken)
        {
            if (!IsValidSessionId(id) || string.IsNullOrEmpty(creatorToken))
                return null;

            string expectedToken;
            DropSessionData snapshot;

            lock (_sessionLock)
            {
                if (!_cache.TryGetValue(id, out DropSessionData? session) || session == null)
                    return null;

                expectedToken = session.CreatorToken;
                snapshot = new DropSessionData
                {
                    PublicKeyJson = session.PublicKeyJson,
                    CreatorToken = session.CreatorToken,
                    IsCompleted = session.IsCompleted,
                    EncryptedFileKey = session.EncryptedFileKey,
                    FileId = session.FileId,
                    MetaJson = session.MetaJson
                };
            }

            var expectedBytes = Encoding.UTF8.GetBytes(expectedToken);
            var actualBytes = Encoding.UTF8.GetBytes(creatorToken);
            if (!CryptographicOperations.FixedTimeEquals(expectedBytes, actualBytes))
                return null;

            return snapshot;
        }

        public CompleteSessionResult CompleteSession(string id, string fileId, string encryptedKey, string metaJson)
        {
            if (!IsValidSessionId(id)) return CompleteSessionResult.NotFound;

            lock (_sessionLock)
            {
                if (!_cache.TryGetValue(id, out DropSessionData? session) || session == null)
                    return CompleteSessionResult.NotFound;

                if (session.IsCompleted)
                    return CompleteSessionResult.AlreadyCompleted;

                session.IsCompleted = true;
                session.PublicKeyJson = string.Empty;
                session.FileId = fileId;
                session.EncryptedFileKey = encryptedKey;
                session.MetaJson = metaJson;

                _cache.Set(id, session, new MemoryCacheEntryOptions()
                    .SetAbsoluteExpiration(TimeSpan.FromMinutes(5))
                    .SetSize(1));

                return CompleteSessionResult.Ok;
            }
        }
    }
}