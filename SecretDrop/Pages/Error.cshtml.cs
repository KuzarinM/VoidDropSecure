using System.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace SecretDrop.Pages
{
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    [IgnoreAntiforgeryToken]
    /// <summary>
    /// Страница ошибки с отображением RequestId для диагностики.
    /// </summary>
    public class ErrorModel : PageModel
    {
        /// <summary>
        /// Идентификатор запроса, показывается при отладке ошибок.
        /// </summary>
        public string? RequestId { get; set; }

        /// <summary>
        /// Показывать ли RequestId на странице.
        /// </summary>
        public bool ShowRequestId => !string.IsNullOrEmpty(RequestId);

        private readonly ILogger<ErrorModel> _logger;

        /// <summary>
        /// Создаёт страницу ошибки с указанным логгером.
        /// </summary>
        public ErrorModel(ILogger<ErrorModel> logger)
        {
            _logger = logger;
        }

        /// <summary>
        /// Загружает страницу, присваивая RequestId из трассировки.
        /// </summary>
        public void OnGet()
        {
            RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier;
        }
    }

}
