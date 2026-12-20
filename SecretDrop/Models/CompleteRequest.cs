namespace SecretDrop.Models
{
    /// <summary>
    /// Запрос на завершение сессии "Drop": передаёт зашифрованный ключ файла
    /// и финальные метаданные для генерации ссылки получателя.
    /// </summary>
    public class CompleteRequest
    {
        /// <summary>
        /// ID сессии "Drop".
        /// </summary>
        public string SessionId { get; set; }

        /// <summary>
        /// ID загруженного файла.
        /// </summary>
        public string FileId { get; set; }

        /// <summary>
        /// AES-ключ сессии, зашифрованный RSA-ключом отправителя.
        /// </summary>
        public string EncryptedKey { get; set; }

        /// <summary>
        /// Метаданные для JSON (имя, тип и т.д.).
        /// </summary>
        public string MetaJson { get; set; }
    }
}