using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Extensions.Options;
using SecretDrop.Configurations;
using SecretDrop.Models;
using SecretDrop.Services.Interfaces;

namespace SecretDrop.Pages
{
    [IgnoreAntiforgeryToken]
    /// <summary>
    /// Страница загрузки файла-секрета: инициализация загрузки и приём chunks.
    /// </summary>
    public class IndexModel : PageModel
    {
        private readonly ISecretFileStore _store;
        private readonly AppOptions _appOptions;
        private readonly ICaptchaService _captchaService;

        public IndexModel(ISecretFileStore store, IOptions<AppOptions> appOptions, ICaptchaService captchaService)
        {
            _store = store;
            _appOptions = appOptions.Value;
            _captchaService = captchaService;
        }

        public string PublickKey => _appOptions.CaptchaSiteKey;
        public bool IsCaptchaEnabled => _appOptions.UseCaptcha;

        public void OnGet() { }

        public async Task<IActionResult> OnPostInit([FromBody] InitRequest? req)
        {
            if (req == null)
                return BadRequest("Invalid request body.");

            if (!await _captchaService.VerifyToken(req.CaptchaToken ?? ""))
                return BadRequest("Captcha validation failed.");

            if (req.Ttl < _appOptions.MinTtlMinutes || req.Ttl > _appOptions.MaxTtlMinutes)
                return BadRequest($"TTL must be between {_appOptions.MinTtlMinutes} and {_appOptions.MaxTtlMinutes} minutes.");

            if (req.Limit < 1 || req.Limit > _appOptions.MaxDownloadLimit)
                return BadRequest($"Limit must be between 1 and {_appOptions.MaxDownloadLimit}.");

            if (string.IsNullOrWhiteSpace(req.Meta) || req.Meta.Length > _appOptions.MaxMetaLength || !IsJsonObject(req.Meta))
                return BadRequest("Invalid metadata.");

            if (req.PasswordSalt != null && req.PasswordSalt.Length > 256)
                return BadRequest("Invalid password salt.");

            if (req.WrappedKey != null && req.WrappedKey.Length > 1024)
                return BadRequest("Invalid wrapped key.");

            if (!_store.HasStorageCapacity())
                return StatusCode(StatusCodes.Status507InsufficientStorage, "Storage quota exceeded.");

            var id = _store.InitUpload(req.Meta, req.Ttl, req.Limit, req.PasswordSalt, req.WrappedKey);
            return new JsonResult(new { id });
        }

        public async Task<IActionResult> OnPostChunkAsync(string id)
        {
            if (Request.ContentLength.HasValue && Request.ContentLength.Value > _appOptions.MaxChunkSizeBytes)
                return StatusCode(StatusCodes.Status413PayloadTooLarge, "Chunk exceeds maximum allowed size.");

            var result = await _store.AppendDataAsync(id, Request.Body, HttpContext.RequestAborted);
            return result switch
            {
                AppendChunkResult.Ok => new OkResult(),
                AppendChunkResult.InvalidId => BadRequest("Invalid secret id."),
                AppendChunkResult.NotFound => NotFound("Secret not found or expired."),
                AppendChunkResult.PayloadTooLarge => StatusCode(StatusCodes.Status413PayloadTooLarge, "Upload size limit exceeded."),
                AppendChunkResult.StorageFull => StatusCode(StatusCodes.Status507InsufficientStorage, "Storage quota exceeded."),
                AppendChunkResult.Conflict => StatusCode(StatusCodes.Status409Conflict, "Upload already finalized or busy."),
                _ => StatusCode(StatusCodes.Status500InternalServerError)
            };
        }

        public IActionResult OnPostFinalize(string id)
        {
            return _store.FinalizeUpload(id)
                ? new OkResult()
                : NotFound("Secret not found or expired.");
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