namespace SecretDrop.Models
{
    /// <summary>
    /// Запрос на создание сессии "Drop" - несёт публичный ключ получателя,
    /// зашифрованный для RSA-обмена ключами.
    /// </summary>
    public class CreateSessionRequest
    {
        /// <summary>
        /// Публичный RSA ключ получателя в виде JSON.
        /// </summary>
        public string PublicKey { get; set; }

        /// <summary>
        /// Токен Cloudflare Turnstile (если CAPTCHA включена).
        /// </summary>
        public string CaptchaToken { get; set; }
    }
}