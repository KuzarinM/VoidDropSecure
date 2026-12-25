namespace SecretDrop.Services.Interfaces
{
    /// <summary>
    /// Сервис проверки CAPTCHA (Cloudflare Turnstile).
    /// </summary>
    public interface ICaptchaService
    {
        /// <summary>
        /// Проверяет токен CAPTCHA. Если CAPTCHA отключена, всегда возвращает <c>true</c>.
        /// </summary>
        /// <param name="token">Токен, полученный от виджета Turnstile на клиенте.</param>
        /// <returns><c>true</c>, если токен действителен или CAPTCHA отключена.</returns>
        public Task<bool> VerifyToken(string token);
    }
}
