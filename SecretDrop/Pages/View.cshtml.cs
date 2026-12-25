using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using SecretDrop.Services.Interfaces;

namespace SecretDrop.Pages
{
    /// <summary>
    /// Страница просмотра/скачивания загруженного файла-секрета.
    /// </summary>
    public class ViewModel : PageModel
    {
        private readonly ISecretFileStore _store;

        /// <summary>
        /// Создаёт страницу просмотра с указанным хранилищем.
        /// </summary>
        public ViewModel(ISecretFileStore store) => _store = store;

        /// <summary>
        /// Отрисовывает страницу просмотра.
        /// </summary>
        public void OnGet(string id) { }

        /// <summary>
        /// Возвращает метаданные секрета в виде JSON.
        /// </summary>
        /// <returns>JSON с метаданными или 404, если секрет не найден/истёк.</returns>
        public IActionResult OnGetMeta(string id)
        {
            var meta = _store.GetMeta(id);
            if (meta == null) return NotFound();

            return new JsonResult(meta);
        }

        /// <summary>
        /// Отдаёт файл секрета на скачивание. Увеличивает счётчик загрузок,
        /// при достижении лимита файл помечается на удаление.
        /// </summary>
        /// <returns>Файл <c>application/octet-stream</c> или 404.</returns>
        public IActionResult OnGetDownload(string id)
        {
            var fs = _store.GetFileStream(id);
            if (fs == null) return NotFound();
            return File(fs, "application/octet-stream");
        }
    }
}
