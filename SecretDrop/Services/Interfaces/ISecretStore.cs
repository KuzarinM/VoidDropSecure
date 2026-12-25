namespace SecretDrop.Services.Interfaces
{
    /// <summary>
    /// In-memory хранилище секретов с однократным чтением (write-once read-once).
    /// </summary>
    public interface ISecretStore
    {
        /// <summary>
        /// Сохраняет зашифрованные данные и возвращает ID для однократного чтения.
        /// </summary>
        Task<string> SaveSecretAsync(string encryptedData, TimeSpan ttl);

        /// <summary>
        /// Получает данные по ID и удаляет их из хранилища; <c>null</c>, если ID не найден.
        /// </summary>
        Task<string?> GetAndBurnAsync(string id);
    }
}