using Microsoft.Extensions.Options;
using SecretDrop.Configurations;
using SecretDrop.Services.Interfaces;

namespace SecretDrop.Workers
{
    /// <summary>
    /// Фоновый сервис, который периодически сканирует хранилище файлов
    /// и "сжигает" просроченные секреты.
    /// </summary>
    public class FileCleanupWorker : BackgroundService
    {
        private readonly ISecretFileStore _store;
        private readonly AppOptions _options;
        private readonly ILogger<FileCleanupWorker> _logger;

        /// <summary>
        /// Принимает зависимости и настройки очистителя.
        /// </summary>
        public FileCleanupWorker(ISecretFileStore store, IOptions<AppOptions> options, ILogger<FileCleanupWorker> logger)
        {
            _store = store;
            _options = options.Value;
            _logger = logger;
        }

        /// <summary>
        /// Запускает цикл очистки: раз в интервал удаляет просроченные файлы.
        /// </summary>
        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            _logger.LogInformation("🧹 Cleanup Service started. Interval: {min} min", _options.CleanupIntervalMinutes);

            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    // Ждем N минут
                    await Task.Delay(TimeSpan.FromMinutes(_options.CleanupIntervalMinutes), stoppingToken);

                    _logger.LogInformation("🧹 Running cleanup...");
                    int count = _store.DeleteExpired();
                    if (count > 0) _logger.LogInformation("🔥 Burned {count} expired files.", count);
                }
                catch (TaskCanceledException) { break; }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Error during cleanup");
                }
            }
        }
    }
}