using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Extensions.Options;
using SecretDrop.Configurations;
using SecretDrop.Models;
using SecretDrop.Services.Implementations;
using SecretDrop.Services.Interfaces;

namespace SecretDrop.Pages
{
    [DisableRequestSizeLimit]
    [RequestFormLimits(MultipartBodyLengthLimit = long.MaxValue, ValueLengthLimit = int.MaxValue)]
    [IgnoreAntiforgeryToken]
    /// <summary>
    /// Страница загрузки файла-секрета: инициализация загрузки и приём chunks.
    /// </summary>
    public class IndexModel : PageModel
    {
        private readonly ISecretFileStore _store;
        private readonly AppOptions _appOptions;
        private readonly ICaptchaService _captchaService;

        /// <summary>
        /// Создаёт страницу загрузки с указанными зависимостями.
        /// </summary>
        public IndexModel(ISecretFileStore store, IOptions<AppOptions> appOptions, ICaptchaService captchaService)
        {
            _store = store;
            _appOptions = appOptions.Value;
            _captchaService = captchaService;
        }

        /// <summary>
        /// Публичный ключ CAPTCHA для виджета на фронтенде.
        /// </summary>
        public string PublickKey =>_appOptions.CaptchaSiteKey;
        /// <summary>
        /// Включена ли CAPTCHA.
        /// </summary>
        public bool IsCaptchaEnabled => _appOptions.UseCaptcha;

        /// <summary>
        /// Отрисовывает страницу загрузки.
        /// </summary>
        public void OnGet() { }

        // 1. Старт сессии загрузки
        /// <summary>
        /// Обработчик инициализации загрузки: проверяет CAPTCHA и создаёт слот загрузки.
        /// </summary>
        /// <returns>JSON <c>{ id }</c> с идентификатором загрузки или 400 при неверной CAPTCHA.</returns>
        public async Task<IActionResult> OnPostInit([FromBody] InitRequest req)
        {
            // Валидация капчи
            if (!await _captchaService.VerifyToken(req.CaptchaToken ?? ""))
            {
                return BadRequest("Captcha validation failed.");
            }

            var id = _store.InitUpload(req.Meta, req.Ttl, req.Limit, req.PasswordSalt, req.WrappedKey);
            return new JsonResult(new { id });
        }

        /// <summary>
        /// Обработчик добавления куска данных в загружаемый файл.
        /// </summary>
        /// <returns>200 OK, если chunk записан.</returns>
        public async Task<IActionResult> OnPostChunkAsync(string id)
        {
            await _store.AppendDataAsync(id, Request.Body);
            return new OkResult();
        }
    }
}
