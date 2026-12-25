namespace SecretDrop.Models
{
    /// <summary>
    /// Данные сессии "Drop", хранимой в <see cref="Microsoft.Extensions.Caching.Memory.IMemoryCache"/>.
    /// </summary>
    public class DropSessionData
    {
        /// <summary>
        /// Публичный RSA ключ получателя в виде JSON.
        /// </summary>
        public string PublicKeyJson { get; set; } // Публичный RSA ключ получателя

        /// <summary>
        /// Флаг завершения загрузки.
        /// </summary>
        public bool IsCompleted { get; set; }

        /// <summary>
        /// AES-ключ сессии, зашифрованный RSA-ключом отправителя.
        /// </summary>
        public string? EncryptedFileKey { get; set; } // AES ключ, зашифрованный RSA

        /// <summary>
        /// ID загруженного файла.
        /// </summary>
        public string? FileId { get; set; }           // ID загруженного файла

        /// <summary>
        /// Метаданные для JSON (имя, тип).
        /// </summary>
        public string? MetaJson { get; set; }         // Метаданные (имя, тип)

        /// <summary>
        /// Секретный токен создателя сессии (требуется для опроса статуса Check).
        /// </summary>
        public string CreatorToken { get; set; } = string.Empty;
    }
}