using System.Buffers;
using System.Text.Json;
using Microsoft.Extensions.Options;
using SecretDrop.Configurations;
using SecretDrop.Models;
using SecretDrop.Services.Interfaces;

namespace SecretDrop.Services.Implementations
{
    public class FileStoreService : ISecretFileStore
    {
        private readonly string _storagePath;
        private readonly string _storageRootWithSeparator;
        private readonly AppOptions _options;
        private readonly object _ioLock = new();
        private readonly HashSet<string> _activeUploads = new(StringComparer.OrdinalIgnoreCase);

        private static readonly StringComparison PathComparison =
            OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;

        public FileStoreService(IOptions<AppOptions> options)
        {
            _options = options.Value;
            _storagePath = Path.GetFullPath(_options.StoragePath);
            _storageRootWithSeparator = _storagePath.EndsWith(Path.DirectorySeparatorChar)
                ? _storagePath
                : _storagePath + Path.DirectorySeparatorChar;

            if (!Directory.Exists(_storagePath)) Directory.CreateDirectory(_storagePath);
        }

        private static bool IsValidId(string? id) =>
            !string.IsNullOrEmpty(id) && Guid.TryParseExact(id, "N", out _);

        private string GetSafePath(string id, string extension)
        {
            if (!IsValidId(id))
                throw new ArgumentException("Invalid secret id.", nameof(id));

            var fullPath = Path.GetFullPath(Path.Combine(_storagePath, id + extension));
            if (!fullPath.StartsWith(_storageRootWithSeparator, PathComparison))
                throw new UnauthorizedAccessException("Path traversal detected.");

            return fullPath;
        }

        private static void WriteFileAtomic(string targetPath, byte[] data)
        {
            var tmpPath = $"{targetPath}.{Guid.NewGuid():N}.tmp";
            try
            {
                File.WriteAllBytes(tmpPath, data);
                File.Move(tmpPath, targetPath, overwrite: true);
            }
            catch
            {
                try { if (File.Exists(tmpPath)) File.Delete(tmpPath); } catch { }
                throw;
            }
        }

        private long GetMaxEncryptedFileSize()
        {
            const long clientChunkSize = 4L * 1024 * 1024;
            const long gcmTagSize = 16L;

            long maxRaw = _options.MaxUploadSizeBytes;
            if (maxRaw <= 0) return 0;

            long chunks = (maxRaw + clientChunkSize - 1) / clientChunkSize;
            long overhead = Math.Max(1, chunks) * gcmTagSize;

            return maxRaw > long.MaxValue - overhead ? long.MaxValue : maxRaw + overhead;
        }

        private long GetStorageUsageBytes()
        {
            long total = 0;
            foreach (var file in Directory.EnumerateFiles(_storagePath, "*.dat"))
            {
                try { total += new FileInfo(file).Length; }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
            return total;
        }

        public bool HasStorageCapacity()
        {
            if (_options.MaxStorageSizeBytes <= 0) return true;
            return GetStorageUsageBytes() < _options.MaxStorageSizeBytes;
        }

        public string InitUpload(string metadataJson, int ttlMinutes, int downloadLimit, string? pwdSalt, string? wrappedKey)
        {
            var id = Guid.NewGuid().ToString("N");
            var meta = new SecretMetadata
            {
                MetaJson = metadataJson,
                ExpiresAt = DateTime.UtcNow.AddMinutes(ttlMinutes),
                MaxDownloads = downloadLimit,
                CurrentDownloads = 0,
                HasPassword = !string.IsNullOrEmpty(wrappedKey),
                PasswordSalt = pwdSalt,
                WrappedKey = wrappedKey,
                IsReady = false
            };

            var jsonBytes = JsonSerializer.SerializeToUtf8Bytes(meta);
            var metaPath = GetSafePath(id, ".json");
            var dataPath = GetSafePath(id, ".dat");

            lock (_ioLock)
            {
                File.Create(dataPath).Close();
                WriteFileAtomic(metaPath, jsonBytes);
            }

            return id;
        }

        public async Task<AppendChunkResult> AppendDataAsync(string id, Stream dataStream, CancellationToken cancellationToken = default)
        {
            if (!IsValidId(id)) return AppendChunkResult.InvalidId;

            var metaPath = GetSafePath(id, ".json");
            var dataPath = GetSafePath(id, ".dat");

            lock (_ioLock)
            {
                if (!File.Exists(metaPath) || !File.Exists(dataPath))
                    return AppendChunkResult.NotFound;

                SecretMetadata? meta;
                try
                {
                    meta = JsonSerializer.Deserialize<SecretMetadata>(File.ReadAllText(metaPath));
                }
                catch
                {
                    return AppendChunkResult.NotFound;
                }

                if (meta == null || DateTime.UtcNow > meta.ExpiresAt)
                    return AppendChunkResult.NotFound;

                if (meta.IsReady || !_activeUploads.Add(id))
                    return AppendChunkResult.Conflict;
            }

            try
            {
                var maxChunkSize = _options.MaxChunkSizeBytes;
                var maxEncryptedFileSize = GetMaxEncryptedFileSize();
                var maxStorageSize = _options.MaxStorageSizeBytes;
                var currentStorageUsage = maxStorageSize > 0 ? GetStorageUsageBytes() : 0;

                using var fs = new FileStream(dataPath, FileMode.Append, FileAccess.Write, FileShare.None, 81920, useAsync: true);
                long currentFileLength = fs.Length;

                var buffer = ArrayPool<byte>.Shared.Rent(81920);
                long chunkBytesWritten = 0;
                try
                {
                    while (true)
                    {
                        int bytesRead = await dataStream.ReadAsync(buffer.AsMemory(0, buffer.Length), cancellationToken);
                        if (bytesRead == 0) break;

                        chunkBytesWritten += bytesRead;
                        if (chunkBytesWritten > maxChunkSize ||
                            currentFileLength + chunkBytesWritten > maxEncryptedFileSize)
                        {
                            return AppendChunkResult.PayloadTooLarge;
                        }

                        if (maxStorageSize > 0 && currentStorageUsage + chunkBytesWritten > maxStorageSize)
                        {
                            return AppendChunkResult.StorageFull;
                        }

                        await fs.WriteAsync(buffer.AsMemory(0, bytesRead), cancellationToken);
                    }
                }
                finally
                {
                    ArrayPool<byte>.Shared.Return(buffer);
                }

                return AppendChunkResult.Ok;
            }
            finally
            {
                lock (_ioLock)
                {
                    _activeUploads.Remove(id);
                }
            }
        }

        public bool FinalizeUpload(string id)
        {
            if (!IsValidId(id)) return false;

            var metaPath = GetSafePath(id, ".json");
            var dataPath = GetSafePath(id, ".dat");

            lock (_ioLock)
            {
                if (_activeUploads.Contains(id)) return false;
                if (!File.Exists(metaPath) || !File.Exists(dataPath)) return false;

                SecretMetadata? meta;
                try
                {
                    meta = JsonSerializer.Deserialize<SecretMetadata>(File.ReadAllText(metaPath));
                }
                catch
                {
                    return false;
                }

                if (meta == null || DateTime.UtcNow > meta.ExpiresAt) return false;
                if (meta.IsReady) return true;

                meta.IsReady = true;
                var updatedJson = JsonSerializer.SerializeToUtf8Bytes(meta);
                WriteFileAtomic(metaPath, updatedJson);
                return true;
            }
        }

        public SecretMetadata? GetMeta(string id)
        {
            if (!IsValidId(id)) return null;

            var metaPath = GetSafePath(id, ".json");

            lock (_ioLock)
            {
                if (!File.Exists(metaPath)) return null;

                try
                {
                    var meta = JsonSerializer.Deserialize<SecretMetadata>(File.ReadAllText(metaPath));
                    if (meta == null || !meta.IsReady || DateTime.UtcNow > meta.ExpiresAt)
                        return null;

                    return meta;
                }
                catch
                {
                    return null;
                }
            }
        }

        public FileStream? GetFileStream(string id)
        {
            if (!IsValidId(id)) return null;

            var metaPath = GetSafePath(id, ".json");
            var dataPath = GetSafePath(id, ".dat");

            lock (_ioLock)
            {
                if (!File.Exists(metaPath) || !File.Exists(dataPath)) return null;

                SecretMetadata? meta;
                try
                {
                    meta = JsonSerializer.Deserialize<SecretMetadata>(File.ReadAllText(metaPath));
                }
                catch { return null; }

                if (meta == null || !meta.IsReady || DateTime.UtcNow > meta.ExpiresAt)
                    return null;

                meta.CurrentDownloads++;
                bool shouldBurn = meta.CurrentDownloads >= meta.MaxDownloads;

                if (shouldBurn)
                {
                    File.Delete(metaPath);
                }
                else
                {
                    var updatedJson = JsonSerializer.SerializeToUtf8Bytes(meta);
                    WriteFileAtomic(metaPath, updatedJson);
                }

                var fileOptions = FileOptions.Asynchronous | FileOptions.SequentialScan;
                if (shouldBurn)
                {
                    fileOptions |= FileOptions.DeleteOnClose;
                }

                return new FileStream(
                    dataPath,
                    FileMode.Open,
                    FileAccess.Read,
                    FileShare.Read | FileShare.Delete,
                    4096,
                    fileOptions);
            }
        }

        public int DeleteExpired()
        {
            int count = 0;
            var now = DateTime.UtcNow;

            lock (_ioLock)
            {
                foreach (var metaFile in Directory.GetFiles(_storagePath, "*.json"))
                {
                    var id = Path.GetFileNameWithoutExtension(metaFile);
                    if (!IsValidId(id) || _activeUploads.Contains(id)) continue;

                    try
                    {
                        var meta = JsonSerializer.Deserialize<SecretMetadata>(File.ReadAllText(metaFile));
                        if (meta != null && now > meta.ExpiresAt)
                        {
                            File.Delete(metaFile);
                            var dataPath = GetSafePath(id, ".dat");
                            if (File.Exists(dataPath)) File.Delete(dataPath);
                            count++;
                        }
                    }
                    catch (JsonException)
                    {
                        // Удаляем действительно битый JSON, только если он не свежий
                        if (File.GetLastWriteTimeUtc(metaFile) < now.AddMinutes(-5))
                        {
                            try { File.Delete(metaFile); } catch { }
                        }
                    }
                    catch (IOException) { }
                    catch (UnauthorizedAccessException) { }
                }

                foreach (var dataFile in Directory.GetFiles(_storagePath, "*.dat"))
                {
                    var id = Path.GetFileNameWithoutExtension(dataFile);
                    if (!IsValidId(id) || _activeUploads.Contains(id)) continue;

                    var metaPath = GetSafePath(id, ".json");
                    if (!File.Exists(metaPath) && File.GetLastWriteTimeUtc(dataFile) < now.AddHours(-1))
                    {
                        try { File.Delete(dataFile); } catch { }
                    }
                }

                foreach (var tmpFile in Directory.GetFiles(_storagePath, "*.tmp"))
                {
                    try
                    {
                        if (File.GetLastWriteTimeUtc(tmpFile) < now.AddHours(-1))
                            File.Delete(tmpFile);
                    }
                    catch { }
                }
            }

            return count;
        }
    }
}