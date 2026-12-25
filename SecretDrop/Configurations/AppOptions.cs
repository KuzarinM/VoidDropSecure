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
        /// Максимальный размер одного загружаемого файла в байтах (по умолчанию 5 ГБ).
        /// </summary>
        public long MaxUploadSizeBytes { get; set; } = 5L * 1024 * 1024 * 1024;

        /// <summary>
        /// Максимальный размер одного чанка / HTTP-запроса (4 МБ + запас под тег AES-GCM).
        /// </summary>
        public long MaxChunkSizeBytes { get; set; } = 4L * 1024 * 1024 + 1024;

        /// <summary>
        /// Общая квота хранилища в байтах (по умолчанию 20 ГБ; 0 — без ограничения).
        /// </summary>
        public long MaxStorageSizeBytes { get; set; } = 20L * 1024 * 1024 * 1024;

        /// <summary>
        /// Минимальный TTL секрета в минутах.
        /// </summary>
        public int MinTtlMinutes { get; set; } = 5;

        /// <summary>
        /// Максимальный TTL секрета в минутах (по умолчанию 7 дней).
        /// </summary>
        public int MaxTtlMinutes { get; set; } = 10080;

        /// <summary>
        /// Максимальное допустимое число скачиваний.
        /// </summary>
        public int MaxDownloadLimit { get; set; } = 100;

        /// <summary>
        /// Максимальная длина строки метаданных (в символах).
        /// </summary>
        public int MaxMetaLength { get; set; } = 4096;

        /// <summary>
        /// Максимальная длина публичного RSA-ключа сессии (в символах).
        /// </summary>
        public int MaxPublicKeyLength { get; set; } = 8192;

        /// <summary>
        /// Максимальное число записей в IMemoryCache.
        /// </summary>
        public int MemoryCacheSizeLimit { get; set; } = 1024;

        /// <summary>
        /// Включена ли проверка CAPTCHA (Cloudflare Turnstile).
        /// </summary>
        public bool UseCaptcha { get; set; } = false;

        /// <summary>
        /// Секретный ключ CAPTCHA для сервера.
        /// </summary>
        public string CaptchaSecretKey { get; set; } = string.Empty;

        /// <summary>
        /// Публичный ключ CAPTCHA для фронтенда.
        /// </summary>
        public string CaptchaSiteKey { get; set; } = string.Empty;
    }
}