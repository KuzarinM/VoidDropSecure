using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Extensions.Options;
using SecretDrop.Configurations;
using SecretDrop.Models;
using SecretDrop.Services.Implementations;
using SecretDrop.Services.Interfaces;

namespace SecretDrop.Pages
{
    [IgnoreAntiforgeryToken]
    /// <summary>
    /// Страница "Drop": обмен секретом через сессию-посредник
    /// (создание сессии, отправка файла, проверка завершения).
    /// </summary>
    public class RequestModel : PageModel
    {
        private readonly IDropSessionStore _dropStore;
        private readonly ISecretFileStore _fileStore;
        private readonly ICaptchaService _captchaService;
        private readonly AppOptions _appOptions;

        /// <summary>
        /// Создаёт страницу "Drop" с указанными зависимостями.
        /// </summary>
        public RequestModel(IDropSessionStore dropStore, ISecretFileStore fileStore, IOptions<AppOptions> options, ICaptchaService captchaService)
        {
            _dropStore = dropStore;
            _fileStore = fileStore;
            _appOptions = options.Value;
            _captchaService = captchaService;
        }

        // Данные для View
        /// <summary>
        /// ID активной сессии "Drop".
        /// </summary>
        public string? SessionId { get; set; }
        /// <summary>
        /// Публичный RSA-ключ получателя (для шифрования ключа на клиенте).
        /// </summary>
        public string? ReceiverPublicKey { get; set; }
        /// <summary>
        /// <c>true</c>, если открыта страница отправителя (есть SessionId), иначе — создателя.
        /// </summary>
        public bool IsSenderMode => !string.IsNullOrEmpty(SessionId);

        /// <summary>
        /// Публичный ключ CAPTCHA для виджета на фронтенде.
        /// </summary>
        public string PublickKey => _appOptions.CaptchaSiteKey;
        /// <summary>
        /// Включена ли CAPTCHA.
        /// </summary>
        public bool IsCaptchaEnabled => _appOptions.UseCaptcha;

        /// <summary>
        /// Отрисовывает страницу: без <paramref name="id"/> — режим создания,
        /// с <paramref name="id"/> — режим отправителя (поиск сессии).
        /// </summary>
        public IActionResult OnGet(string? id)
        {
            if (string.IsNullOrEmpty(id)) return Page(); // Mode: Creator

            // Mode: Sender
            var session = _dropStore.GetSession(id);
            if (session == null || session.IsCompleted) return RedirectToPage("/Error");

            SessionId = id;
            ReceiverPublicKey = session.PublicKeyJson;
            return Page();
        }

        // 1. Creator создает сессию
        /// <summary>
        /// 1. Создатель: создаёт новую сессию "Drop" для публичного ключа получателя.
        /// </summary>
        /// <returns>JSON <c>{ id }</c> с идентификатором сессии или 400 при неверной CAPTCHA.</returns>
        public async Task<IActionResult> OnPostCreateSession([FromBody] CreateSessionRequest req)
        {
            // Валидация капчи
            if (!await _captchaService.VerifyToken(req.CaptchaToken ?? ""))
            {
                return BadRequest("Captcha validation failed.");
            }

            // 2. Создание сессии (используем req.PublicKey вместо publicKey)
            var id = _dropStore.CreateSession(req.PublicKey);
            return new JsonResult(new { id });
        }

        // 2. Creator поллит статус
        /// <summary>
        /// 2. Создатель: опрос статуса сессии (завершился ли обмен файлом).
        /// </summary>
        /// <returns>202, если сессия ещё обрабатывается; JSON с <c>fileId</c> и <c>encryptedKey</c>, если завершена; 404, если сессии нет.</returns>
        public IActionResult OnGetCheck(string id)
        {
            var session = _dropStore.GetSession(id);
            if (session == null) return NotFound();
            if (!session.IsCompleted) return new StatusCodeResult(202); // 202 Accepted (Processing)

            return new JsonResult(new
            {
                fileId = session.FileId,
                encryptedKey = session.EncryptedFileKey
            });
        }

        // 3. Sender загружает файл (Init -> Chunk -> Complete)
        // Init и Chunk используем стандартные из Index.cshtml (или дублируем логику), 
        // но здесь нам нужен метод завершения "Сделки".

        /// <summary>
        /// 3. Отправитель: завершает сессию после загрузки файла (Init → Chunk → Complete).
        /// Init и Chunk выполняются через Index.cshtml, а Complete привязан только к этой странице.
        /// </summary>
        public IActionResult OnPostCompleteSession([FromBody] CompleteRequest req)
        {
            _dropStore.CompleteSession(req.SessionId, req.FileId, req.EncryptedKey, req.MetaJson);
            return new OkResult();
        }
    }
}
