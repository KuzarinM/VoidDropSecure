using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Http.Features;
using SecretDrop.Configurations;
using SecretDrop.Services.Implementations;
using SecretDrop.Services.Interfaces;
using SecretDrop.Workers;
using System.Security.Cryptography;

var builder = WebApplication.CreateBuilder(args);

// 1. Загружаем конфиг
builder.Services.Configure<AppOptions>(
    builder.Configuration.GetSection(AppOptions.Section));

var appOptions = builder.Configuration
    .GetSection(AppOptions.Section)
    .Get<AppOptions>() ?? new AppOptions();

// 2. Лимит Kestrel на размер одного HTTP-запроса (чанка), а не всего файла
var singleRequestLimit = Math.Max(appOptions.MaxChunkSizeBytes, 64L * 1024);
builder.WebHost.ConfigureKestrel(options =>
{
    options.Limits.MaxRequestBodySize = singleRequestLimit;
});

builder.Services.Configure<FormOptions>(x =>
{
    x.ValueLengthLimit = 1024 * 1024;
    x.MultipartBodyLengthLimit = singleRequestLimit;
});

// 3. Ограничение размера IMemoryCache
builder.Services.AddMemoryCache(options =>
{
    options.SizeLimit = appOptions.MemoryCacheSizeLimit;
});

// 4. Rate Limiting (по IP и handler-у)
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(httpContext =>
    {
        var ip = httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
        var handler = httpContext.Request.Query["handler"].ToString().ToLowerInvariant();
        var method = httpContext.Request.Method;

        var (bucket, permitLimit) = (method, handler) switch
        {
            ("POST", "init") => ("init", 10),
            ("POST", "createsession") => ("createsession", 10),
            ("POST", "completesession") => ("completesession", 20),
            ("POST", "chunk") => ("chunk", 1000), // до ~4 ГБ/мин при чанках по 4 МБ
            ("GET", "check") => ("check", 60),    // поллинг раз в 2 сек = 30/мин
            ("GET", "meta") or ("GET", "download") => ("view", 60),
            ("POST", "finalize") => ("finalize", 30),
            _ => ("default", 120)
        };

        return RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: $"{ip}:{bucket}",
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = permitLimit,
                Window = TimeSpan.FromMinutes(1),
                QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
                QueueLimit = 0,
                AutoReplenishment = true
            });
    });
});

// 5. Регистрация сервисов
builder.Services.AddRazorPages();
builder.Services.AddSingleton<ISecretFileStore, FileStoreService>();
builder.Services.AddHostedService<FileCleanupWorker>();
builder.Services.AddSingleton<IDropSessionStore, DropSessionStore>();
builder.Services.AddHttpClient<ICaptchaService, CaptchaService>(client =>
{
    client.Timeout = TimeSpan.FromSeconds(10);
});

builder.Services.Configure<RouteOptions>(options =>
{
    options.LowercaseUrls = true;
    options.LowercaseQueryStrings = false;
});

var app = builder.Build();

// Базовые заголовки безопасности для всех ответов (включая статику)
app.Use(async (context, next) =>
{
    var nonce = Convert.ToBase64String(RandomNumberGenerator.GetBytes(16));
    context.Items["csp-nonce"] = nonce;

    var isStreamSaverMitm = context.Request.Path.Equals("/streamsaver/mitm.html", StringComparison.OrdinalIgnoreCase);

    var headers = context.Response.Headers;
    headers["X-Content-Type-Options"] = "nosniff";
    headers["X-Frame-Options"] = isStreamSaverMitm ? "SAMEORIGIN" : "DENY";
    headers["Referrer-Policy"] = "no-referrer";
    headers["Permissions-Policy"] = "camera=(), microphone=(), geolocation=()";

    var frameAncestors = isStreamSaverMitm ? "'self'" : "'none'";

    headers["Content-Security-Policy"] =
        "default-src 'self'; " +
        "script-src 'self' 'unsafe-inline' https://cdn.tailwindcss.com https://cdn.jsdelivr.net https://cdnjs.cloudflare.com https://challenges.cloudflare.com; " +
        "style-src 'self' 'unsafe-inline' https://cdn.jsdelivr.net https://fonts.googleapis.com; " +
        "font-src 'self' https://cdn.jsdelivr.net https://fonts.gstatic.com data:; " +
        "img-src 'self' data: blob:; " +
        "connect-src 'self' https://challenges.cloudflare.com; " +
        "frame-src 'self' https://challenges.cloudflare.com; " +
        "worker-src 'self'; " +
        "object-src 'none'; " +
        "base-uri 'self'; " +
        $"frame-ancestors {frameAncestors}; " +
        "form-action 'self';";

    await next();
});

app.UseStaticFiles();

// Запрещаем кэширование динамических страниц и всех API-хендлеров (?handler=...)
// (статика обрабатывается выше и продолжает нормально кэшироваться с asp-append-version)
app.Use(async (context, next) =>
{
    var headers = context.Response.Headers;
    headers["Cache-Control"] = "no-store, no-cache, must-revalidate";
    headers["Pragma"] = "no-cache";
    await next();
});

app.UseRouting();
app.UseRateLimiter();
app.MapRazorPages();
app.Run();