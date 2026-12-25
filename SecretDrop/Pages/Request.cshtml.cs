using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Extensions.Options;
using SecretDrop.Configurations;
using SecretDrop.Models;
using SecretDrop.Services.Implementations;
using SecretDrop.Services.Interfaces;
using System.Text.Json;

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
        public async Task<IActionResult> OnPostCreateSession([FromBody] CreateSessionRequest? req)
        {
            if (req == null)
                return BadRequest("Invalid request body.");

            if (!await _captchaService.VerifyToken(req.CaptchaToken ?? ""))
                return BadRequest("Captcha validation failed.");

            if (string.IsNullOrWhiteSpace(req.PublicKey) ||
                req.PublicKey.Length > _appOptions.MaxPublicKeyLength ||
                !IsJsonObject(req.PublicKey))
            {
                return BadRequest("Invalid public key.");
            }

            var (id, creatorToken) = _dropStore.CreateSession(req.PublicKey);
            return new JsonResult(new { id, creatorToken });
        }

        // 2. Creator поллит статус (требует заголовок X-Creator-Token)
        public IActionResult OnGetCheck(string id)
        {
            var creatorToken = Request.Headers["X-Creator-Token"].ToString();
            var session = _dropStore.GetSessionForCreator(id, creatorToken);
            if (session == null) return NotFound();

            if (!session.IsCompleted) return new StatusCodeResult(StatusCodes.Status202Accepted);

            return new JsonResult(new
            {
                fileId = session.FileId,
                encryptedKey = session.EncryptedFileKey
            });
        }

        // 3. Sender завершает сессию после загрузки и финализации файла
        public IActionResult OnPostCompleteSession([FromBody] CompleteRequest? req)
        {
            if (req == null)
                return BadRequest("Invalid request body.");

            if (!Guid.TryParseExact(req.SessionId, "N", out _) ||
                !Guid.TryParseExact(req.FileId, "N", out _))
            {
                return BadRequest("Invalid session or file id.");
            }

            if (string.IsNullOrWhiteSpace(req.EncryptedKey) || req.EncryptedKey.Length > 2048)
                return BadRequest("Invalid encrypted key.");

            if (req.MetaJson != null && req.MetaJson.Length > _appOptions.MaxMetaLength)
                return BadRequest("Invalid metadata.");

            // Проверяем, что файл реально существует, финализирован и не просрочен
            if (_fileStore.GetMeta(req.FileId) == null)
                return NotFound("File not found or not finalized.");

            var result = _dropStore.CompleteSession(req.SessionId, req.FileId, req.EncryptedKey, req.MetaJson ?? string.Empty);
            return result switch
            {
                CompleteSessionResult.Ok => new OkResult(),
                CompleteSessionResult.NotFound => NotFound("Session not found or expired."),
                CompleteSessionResult.AlreadyCompleted => StatusCode(StatusCodes.Status409Conflict, "Session already completed."),
                _ => StatusCode(StatusCodes.Status500InternalServerError)
            };
        }

        private static bool IsJsonObject(string json)
        {
            try
            {
                using var doc = JsonDocument.Parse(json);
                return doc.RootElement.ValueKind == JsonValueKind.Object;
            }
            catch (JsonException)
            {
                return false;
            }
        }
    }
}
