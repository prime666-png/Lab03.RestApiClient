using System.Collections.Concurrent;
using Lab03.RestApiClient.Models;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

namespace Lab03.RestApiClient.Server;

/// <summary>
/// Встроенный учебный локальный сервер REST API для автономного тестирования всех операций клиента
/// (п. 3.6: "Протестировать клиент на локальном сервере или публичном API").
/// </summary>
public sealed class LocalTestApiServer : IAsyncDisposable
{
    private WebApplication? _app;
    public string BaseUrl { get; }

    public LocalTestApiServer(int port = 5180)
    {
        BaseUrl = $"http://127.0.0.1:{port}/";
    }

    public async Task StartAsync()
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseUrls(BaseUrl);
        builder.Logging.ClearProviders();

        _app = builder.Build();

        var store = new ConcurrentDictionary<int, TodoTask>();
        var initialTasks = new[]
        {
            new TodoTask { Id = 1, UserId = 1, Title = "Изучить методы протокола HTTP и коды состояния", Completed = true },
            new TodoTask { Id = 2, UserId = 1, Title = "Настроить HttpClient и IHttpClientFactory через DI", Completed = true },
            new TodoTask { Id = 3, UserId = 1, Title = "Реализовать интерфейс IApiClient и JSON-сериализацию", Completed = true },
            new TodoTask { Id = 4, UserId = 2, Title = "Добавить повторные попытки (Retry) и тайм-ауты", Completed = false },
            new TodoTask { Id = 5, UserId = 2, Title = "Реализовать кэширование GET-запросов и пагинацию", Completed = false },
            new TodoTask { Id = 6, UserId = 3, Title = "Реализовать загрузку файла через MultipartFormDataContent", Completed = false },
            new TodoTask { Id = 7, UserId = 3, Title = "Подготовить отчёт в README.md для сдачи зачёта", Completed = false }
        };

        foreach (var t in initialTasks)
            store[t.Id] = t;

        int nextId = 8;

        // GET /todos (с поддержкой пагинации ?_page=1&_limit=5)
        _app.MapGet("/todos", (HttpRequest req) =>
        {
            var items = store.Values.OrderBy(t => t.Id).AsEnumerable();

            if (int.TryParse(req.Query["_page"], out int page) &&
                int.TryParse(req.Query["_limit"], out int limit) &&
                page > 0 && limit > 0)
            {
                items = items.Skip((page - 1) * limit).Take(limit);
            }

            return Results.Json(items.ToList());
        });

        // GET /todos/{id}
        _app.MapGet("/todos/{id:int}", (int id) =>
        {
            return store.TryGetValue(id, out var task)
                ? Results.Json(task)
                : Results.NotFound(new { error = $"Задача с ID {id} не найдена" });
        });

        // POST /todos
        _app.MapPost("/todos", (TodoTask input) =>
        {
            int id = Interlocked.Increment(ref nextId);
            input.Id = id;
            store[id] = input;
            return Results.Created($"/todos/{id}", input);
        });

        // PUT /todos/{id}
        _app.MapPut("/todos/{id:int}", (int id, TodoTask input) =>
        {
            if (!store.ContainsKey(id))
                return Results.NotFound(new { error = $"Задача с ID {id} не найдена" });

            input.Id = id;
            store[id] = input;
            return Results.Json(input);
        });

        // DELETE /todos/{id}
        _app.MapDelete("/todos/{id:int}", (int id) =>
        {
            return store.TryRemove(id, out _)
                ? Results.NoContent()
                : Results.NotFound(new { error = $"Задача с ID {id} не найдена" });
        });

        // POST /upload (Дополнительное задание 2.3.4: загрузка файла)
        _app.MapPost("/upload", async (HttpRequest request) =>
        {
            if (!request.HasFormContentType)
                return Results.BadRequest(new { error = "Ожидался multipart/form-data запрос" });

            var form = await request.ReadFormAsync();
            var file = form.Files.GetFile("file");
            if (file == null)
                return Results.BadRequest(new { error = "Файл 'file' не найден в форме" });

            string uploadsDir = Path.Combine(AppContext.BaseDirectory, "UploadedFiles");
            Directory.CreateDirectory(uploadsDir);
            string savedPath = Path.Combine(uploadsDir, file.FileName);

            await using var fs = File.Create(savedPath);
            await file.CopyToAsync(fs);

            return Results.Ok(new
            {
                status = "Файл успешно загружен на сервер",
                fileName = file.FileName,
                sizeBytes = file.Length,
                timestamp = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")
            });
        });

        await _app.StartAsync();
    }

    public async ValueTask DisposeAsync()
    {
        if (_app != null)
        {
            await _app.StopAsync();
            await _app.DisposeAsync();
        }
    }
}
