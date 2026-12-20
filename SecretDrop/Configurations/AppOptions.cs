namespace SecretDrop.Configurations
{
    /// <summary>
    /// Настройки приложения, загружаемые из секции <c>AppConfig</c>
    /// в appsettings.json или переменных окружения.
    /// </summary>
    public class AppOptions
    {
        /// <summary>
        /// Название секции в appsettings.json / ENV.
        /// </summary>
        public const string Section = "AppConfig";

        /// <summary>
        /// Путь к папке с файлами (в Docker это будет Volume).
        /// </summary>
        public string StoragePath { get; set; } = "SecretData";

        /// <summary>
        /// Как часто запускать чистильщик (в минутах).
        /// </summary>
        public int CleanupIntervalMinutes { get; set; } = 10;

        /// <summary>
        /// Максимальный размер загрузки в байтах (по умолчанию 5 ГБ).
        /// </summary>
        public long MaxUploadSizeBytes { get; set; } = 5L * 1024 * 1024 * 1024;

        /// <summary>
        /// Включена ли проверка CAPTCHA (Cloudflare Turnstile).
        /// </summary>
        public bool UseCaptcha { get; set; } = false;

        /// <summary>
        /// Секретный ключ CAPTCHA для сервера.
        /// </summary>
        public string CaptchaSecretKey { get; set; }  // Ключ для сервера

        /// <summary>
        /// Публичный ключ CAPTCHA для фронтенда.
        /// </summary>
        public string CaptchaSiteKey { get; set; }  // Ключ для фронтенда
    }
}