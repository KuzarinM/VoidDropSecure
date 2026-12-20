using SecretDrop.Models;

namespace SecretDrop.Services.Interfaces
{
    /// <summary>
    /// Файловое хранилище секретов: метаданные (.json) и данные (.dat) на диске.
    /// </summary>
    public interface ISecretFileStore
    {
        /// <summary>
        /// Инициализация загрузки.
        /// </summary>
        string InitUpload(string metadataJson, int ttlMinutes, int downloadLimit, string? pwdSalt, string? wrappedKey);

        /// <summary>
        /// Добавление куска данных.
        /// </summary>
        Task AppendDataAsync(string id, Stream dataStream);

        /// <summary>
        /// Получение метаданных (только чтение, счетчик НЕ меняется).
        /// Используется, чтобы JS мог получить IV и имя файла перед скачиванием.
        /// </summary>
        SecretMetadata? GetMeta(string id);

        /// <summary>
        /// Получение файла (здесь происходит увеличение счетчика и удаление при лимите).
        /// </summary>
        FileStream? GetFileStream(string id);

        /// <summary>
        /// Очистка устаревших файлов (для фонового процесса).
        /// </summary>
        int DeleteExpired();
    }
}