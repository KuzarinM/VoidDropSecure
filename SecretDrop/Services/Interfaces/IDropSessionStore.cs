using SecretDrop.Models;

namespace SecretDrop.Services.Interfaces
{
    /// <summary>
    /// Хранилище сессий "Drop" - временное состояние для передачи файлов
    /// между создателем и получателем секрета.
    /// </summary>
    public interface IDropSessionStore
    {
        /// <summary>
        /// Создаёт новую сессию и возвращает её ID.
        /// </summary>
        /// <param name="publicKeyJson">Публичный RSA ключ получателя в виде JSON.</param>
        string CreateSession(string publicKeyJson);

        /// <summary>
        /// Получает данные сессии по ID или <c>null</c>, если сессия истекла/не найдена.
        /// </summary>
        DropSessionData? GetSession(string id);

        /// <summary>
        /// Помечает сессию как завершённую и сохраняет итоговые данные секрета.
        /// </summary>
        void CompleteSession(string id, string fileId, string encryptedKey, string metaJson);
    }
}