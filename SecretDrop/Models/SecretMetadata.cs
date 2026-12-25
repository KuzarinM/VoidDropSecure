namespace SecretDrop.Models
{
    /// <summary>
    /// Метаданные загруженного файла-секрета, сериализуемые в JSON на диск.
    /// </summary>
    public class SecretMetadata
    {
        /// <summary>
        /// Метаданные для JSON (имя, тип и т.д.).
        /// </summary>
        public string MetaJson { get; set; }

        /// <summary>
        /// Момент окончания срока жизни файла (UTC).
        /// </summary>
        public DateTime ExpiresAt { get; set; }

        /// <summary>
        /// Максимальное число скачиваний.
        /// </summary>
        public int MaxDownloads { get; set; }

        /// <summary>
        /// Текущее число скачиваний.
        /// </summary>
        public int CurrentDownloads { get; set; }

        /// <summary>
        /// Есть ли пароль
        /// </summary>
        public bool HasPassword { get; set; }      // Есть ли пароль?

        /// <summary>
        /// Соль для PBKDF2.
        /// </summary>
        public string? PasswordSalt { get; set; }  // Соль для PBKDF2

        /// <summary>
        /// Файловый ключ, зашифрованный паролем.
        /// </summary>
        public string? WrappedKey { get; set; }    // Файловый ключ, зашифрованный паролем

        /// <summary>
        /// Завершена ли загрузка всех чанков (до финализации файл нельзя скачать).
        /// </summary>
        public bool IsReady { get; set; } = true;
    }
}