namespace SecretDrop.Models
{
    /// <summary>
    /// Запрос на инициализацию загрузки файла-секрета.
    /// </summary>
    public class InitRequest
    {
        /// <summary>
        /// Метаданные для JSON (имя, тип и т.д.).
        /// </summary>
        public string Meta { get; set; }

        /// <summary>
        /// Время жизни сессии в минутах (TTL).
        /// </summary>
        public int Ttl { get; set; }

        /// <summary>
        /// Максимальное число скачиваний.
        /// </summary>
        public int Limit { get; set; }

        /// <summary>
        /// Соль для PBKDF2, если используется парольная защита.
        /// </summary>
        public string? PasswordSalt { get; set; }

        /// <summary>
        /// Файловый ключ, зашифрованный паролем (base64).
        /// </summary>
        public string? WrappedKey { get; set; }

        /// <summary>
        /// Токен Cloudflare Turnstile (если CAPTCHA включена).
        /// </summary>
        public string? CaptchaToken { get; set; }
    }
}