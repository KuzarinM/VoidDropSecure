using SecretDrop.Models;

namespace SecretDrop.Services.Interfaces
{
    public enum CompleteSessionResult
    {
        Ok,
        NotFound,
        AlreadyCompleted
    }

    public interface IDropSessionStore
    {
        /// <summary>
        /// Создаёт новую сессию и возвращает её ID и секретный токен создателя.
        /// </summary>
        (string Id, string CreatorToken) CreateSession(string publicKeyJson);

        /// <summary>
        /// Возвращает данные сессии по ID или <c>null</c>, если сессия не найдена/истекла.
        /// </summary>
        DropSessionData? GetSession(string id);

        /// <summary>
        /// Возвращает снимок сессии только при совпадении <paramref name="creatorToken"/>.
        /// </summary>
        DropSessionData? GetSessionForCreator(string id, string? creatorToken);

        /// <summary>
        /// Атомарно помечает сессию завершённой (повторный вызов вернёт <see cref="CompleteSessionResult.AlreadyCompleted"/>).
        /// </summary>
        CompleteSessionResult CompleteSession(string id, string fileId, string encryptedKey, string metaJson);
    }
}