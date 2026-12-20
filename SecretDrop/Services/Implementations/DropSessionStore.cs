using Microsoft.Extensions.Caching.Memory;
using SecretDrop.Models;
using SecretDrop.Services.Interfaces;

namespace SecretDrop.Services.Implementations
{
    /// <summary>
    /// In-memory хранилище сессий "Drop" на базе <see cref="IMemoryCache"/>.
    /// </summary>
    public class DropSessionStore : IDropSessionStore
    {
        private readonly IMemoryCache _cache;

        // Сессия живет 10 минут. Если User A ушел - сессия умирает.
        private readonly TimeSpan _ttl = TimeSpan.FromMinutes(10);

        /// <summary>
        /// Внедряет кэш памяти для хранения сессий.
        /// </summary>
        public DropSessionStore(IMemoryCache cache) => _cache = cache;

        /// <inheritdoc />
        /// <remarks>Формирует уникальный ID (12 символов) и сохраняет сессию с TTL.</remarks>
        public string CreateSession(string publicKeyJson)
        {
            var id = Guid.NewGuid().ToString("N")[..12]; // Короткий ID
            var session = new DropSessionData
            {
                PublicKeyJson = publicKeyJson,
                IsCompleted = false
            };
            _cache.Set(id, session, _ttl);
            return id;
        }

        /// <inheritdoc />
        public DropSessionData? GetSession(string id)
        {
            _cache.TryGetValue(id, out DropSessionData? session);
            return session;
        }

        /// <inheritdoc />
        /// <remarks>Продлевает время жизни сессии до 5 минут, чтобы пользователь успел забрать файл.</remarks>
        public void CompleteSession(string id, string fileId, string encryptedKey, string metaJson)
        {
            if (_cache.TryGetValue(id, out DropSessionData? session) && session != null)
            {
                session.IsCompleted = true;
                session.FileId = fileId;
                session.EncryptedFileKey = encryptedKey;
                session.MetaJson = metaJson;
                // Продлеваем жизнь сессии, чтобы User A успел забрать данные
                _cache.Set(id, session, TimeSpan.FromMinutes(5));
            }
        }
    }
}