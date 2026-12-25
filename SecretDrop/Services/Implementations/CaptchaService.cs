using System.Text.Json;
using Microsoft.Extensions.Options;
using SecretDrop.Configurations;
using SecretDrop.Services.Interfaces;

namespace SecretDrop.Services.Implementations
{
    /// <summary>
    /// Реализация <see cref="ICaptchaService"/>: проверка токена
    /// Cloudflare Turnstile через API siteverify.
    /// </summary>
    public class CaptchaService : ICaptchaService
    {
        private readonly HttpClient _httpClient;
        private readonly AppOptions _options;
        private readonly ILogger<CaptchaService> _logger;

        private const string VerifyUrl = "https://challenges.cloudflare.com/turnstile/v0/siteverify";

        public CaptchaService(HttpClient httpClient, IOptions<AppOptions> options, ILogger<CaptchaService> logger)
        {
            _httpClient = httpClient;
            _options = options.Value;
            _logger = logger;
        }

        /// <inheritdoc />
        public async Task<bool> VerifyToken(string token)
        {
            if (!_options.UseCaptcha) return true;

            if (string.IsNullOrWhiteSpace(_options.CaptchaSecretKey))
            {
                _logger.LogError("CAPTCHA is enabled, but CaptchaSecretKey is not configured.");
                return false;
            }

            if (string.IsNullOrWhiteSpace(token))
                return false;

            try
            {
                using var content = new FormUrlEncodedContent(new Dictionary<string, string>
                {
                    { "secret", _options.CaptchaSecretKey },
                    { "response", token }
                });

                using var response = await _httpClient.PostAsync(VerifyUrl, content);
                if (!response.IsSuccessStatusCode)
                {
                    _logger.LogWarning("Turnstile siteverify returned status {StatusCode}.", (int)response.StatusCode);
                    return false;
                }

                var json = await response.Content.ReadAsStringAsync();
                using var result = JsonDocument.Parse(json);

                return result.RootElement.TryGetProperty("success", out var successProp)
                       && successProp.ValueKind == JsonValueKind.True;
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
            {
                _logger.LogError(ex, "CAPTCHA verification failed due to network or parse error.");
                return false;
            }
        }
    }
}