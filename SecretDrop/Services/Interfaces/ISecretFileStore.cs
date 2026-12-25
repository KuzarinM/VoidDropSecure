using SecretDrop.Models;

namespace SecretDrop.Services.Interfaces
{
    public enum AppendChunkResult
    {
        Ok,
        InvalidId,
        NotFound,
        Conflict,
        PayloadTooLarge,
        StorageFull
    }

    /// <summary>
    /// Файловое хранилище секретов: метаданные (.json) и данные (.dat) на диске.
    /// </summary>
    public interface ISecretFileStore
    {
        /// <summary>
        /// Проверяет, не исчерпана ли общая квота хранилища.
        /// </summary>
        bool HasStorageCapacity();

        /// <summary>
        /// Инициализация загрузки.
        /// </summary>
        string InitUpload(string metadataJson, int ttlMinutes, int downloadLimit, string? pwdSalt, string? wrappedKey);

        /// <summary>
        /// Добавление куска данных с контролем лимитов размера.
        /// </summary>
        Task<AppendChunkResult> AppendDataAsync(string id, Stream dataStream, CancellationToken cancellationToken = default);

        /// <summary>
        /// Получение метаданных (только чтение, счетчик НЕ меняется).
        /// </summary>
        SecretMetadata? GetMeta(string id);

        /// <summary>
        /// Получение файла (увеличение счетчика и удаление при лимите).
        /// </summary>
        FileStream? GetFileStream(string id);

        /// <summary>
        /// Очистка устаревших файлов (для фонового процесса).
        /// </summary>
        int DeleteExpired();

        /// <summary>
        /// Помечает загрузку завершённой, после чего секрет становится доступен для скачивания.
        /// </summary>
        bool FinalizeUpload(string id);
    }
}