using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Lab03.RestApiClient.Models;

namespace Lab03.RestApiClient.Services;

/// <summary>
/// Типизированный клиент REST API с использованием HttpClient, сериализации JSON,
/// обработкой ошибок сервера, тайм-аутами, повторными попытками (Retry), кэшированием GET-запросов,
/// пагинацией и загрузкой файлов.
/// </summary>
public class TaskApiClient : IApiClient<TodoTask>
{
    private readonly HttpClient _httpClient;
    private readonly JsonSerializerOptions _jsonOptions;
    private readonly ConcurrentDictionary<string, (DateTime ExpiresAt, string JsonPayload)> _getCache = new();
    private readonly TimeSpan _cacheDuration = TimeSpan.FromSeconds(60);
    private const int MaxRetries = 3;

    public TaskApiClient(HttpClient httpClient)
    {
        _httpClient = httpClient;
        _jsonOptions = new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true,
            WriteIndented = true
        };
    }

    public async Task<List<TodoTask>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        string endpoint = "todos";
        string json = await GetWithCacheAndRetryAsync(endpoint, cancellationToken);
        return JsonSerializer.Deserialize<List<TodoTask>>(json, _jsonOptions) ?? new List<TodoTask>();
    }

    public async Task<List<TodoTask>> GetPagedAsync(int page, int pageSize, CancellationToken cancellationToken = default)
    {
        if (page < 1) page = 1;
        if (pageSize < 1) pageSize = 5;

        string endpoint = $"todos?_page={page}&_limit={pageSize}";
        string json = await GetWithCacheAndRetryAsync(endpoint, cancellationToken);
        return JsonSerializer.Deserialize<List<TodoTask>>(json, _jsonOptions) ?? new List<TodoTask>();
    }

    public async Task<TodoTask?> GetByIdAsync(int id, CancellationToken cancellationToken = default)
    {
        string endpoint = $"todos/{id}";
        try
        {
            string json = await GetWithCacheAndRetryAsync(endpoint, cancellationToken);
            return JsonSerializer.Deserialize<TodoTask>(json, _jsonOptions);
        }
        catch (HttpRequestException ex) when (ex.StatusCode == HttpStatusCode.NotFound)
        {
            Console.WriteLine($"[404 Not Found] Сущность с ID={id} не найдена на сервере.");
            return null;
        }
    }

    public async Task<TodoTask?> CreateAsync(TodoTask entity, CancellationToken cancellationToken = default)
    {
        string payload = JsonSerializer.Serialize(entity, _jsonOptions);
        using HttpResponseMessage response = await ExecuteWithRetryAsync(() =>
        {
            var content = new StringContent(payload, Encoding.UTF8, "application/json");
            return _httpClient.PostAsync("todos", content, cancellationToken);
        }, cancellationToken);

        await EnsureSuccessWithDetailsAsync(response);
        ClearCache();

        string responseJson = await response.Content.ReadAsStringAsync(cancellationToken);
        return JsonSerializer.Deserialize<TodoTask>(responseJson, _jsonOptions);
    }

    public async Task<TodoTask?> UpdateAsync(int id, TodoTask entity, CancellationToken cancellationToken = default)
    {
        entity.Id = id;
        string payload = JsonSerializer.Serialize(entity, _jsonOptions);
        using HttpResponseMessage response = await ExecuteWithRetryAsync(() =>
        {
            var content = new StringContent(payload, Encoding.UTF8, "application/json");
            return _httpClient.PutAsync($"todos/{id}", content, cancellationToken);
        }, cancellationToken);

        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            Console.WriteLine($"[404 Not Found] Невозможно обновить: задача с ID={id} не существует.");
            return null;
        }

        await EnsureSuccessWithDetailsAsync(response);
        ClearCache();

        string responseJson = await response.Content.ReadAsStringAsync(cancellationToken);
        return JsonSerializer.Deserialize<TodoTask>(responseJson, _jsonOptions);
    }

    public async Task<bool> DeleteAsync(int id, CancellationToken cancellationToken = default)
    {
        using HttpResponseMessage response = await ExecuteWithRetryAsync(
            () => _httpClient.DeleteAsync($"todos/{id}", cancellationToken),
            cancellationToken);

        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            Console.WriteLine($"[404 Not Found] Невозможно удалить: задача с ID={id} не найдена.");
            return false;
        }

        await EnsureSuccessWithDetailsAsync(response);
        ClearCache();
        return true;
    }

    public async Task<string> UploadFileAsync(string filePath, CancellationToken cancellationToken = default)
    {
        if (!File.Exists(filePath))
        {
            await File.WriteAllTextAsync(filePath, $"Тестовый файл для загрузки в REST API.{Environment.NewLine}Дата: {DateTime.Now:O}", Encoding.UTF8, cancellationToken);
        }

        byte[] fileBytes = await File.ReadAllBytesAsync(filePath, cancellationToken);
        string fileName = Path.GetFileName(filePath);

        using HttpResponseMessage response = await ExecuteWithRetryAsync(() =>
        {
            var multipart = new MultipartFormDataContent();
            var fileContent = new ByteArrayContent(fileBytes);
            fileContent.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
            multipart.Add(fileContent, "file", fileName);
            return _httpClient.PostAsync("upload", multipart, cancellationToken);
        }, cancellationToken);

        await EnsureSuccessWithDetailsAsync(response);
        return await response.Content.ReadAsStringAsync(cancellationToken);
    }

    public void ClearCache()
    {
        _getCache.Clear();
    }

    private async Task<string> GetWithCacheAndRetryAsync(string endpoint, CancellationToken cancellationToken)
    {
        if (_getCache.TryGetValue(endpoint, out var cached) && cached.ExpiresAt > DateTime.UtcNow)
        {
            Console.WriteLine($"[Кэш GET] Возвращён кэшированный ответ для '{endpoint}' (актуален до {cached.ExpiresAt:HH:mm:ss} UTC)");
            return cached.JsonPayload;
        }

        using HttpResponseMessage response = await ExecuteWithRetryAsync(
            () => _httpClient.GetAsync(endpoint, cancellationToken),
            cancellationToken);

        await EnsureSuccessWithDetailsAsync(response);

        string json = await response.Content.ReadAsStringAsync(cancellationToken);
        _getCache[endpoint] = (DateTime.UtcNow.Add(_cacheDuration), json);
        return json;
    }

    private async Task<HttpResponseMessage> ExecuteWithRetryAsync(
        Func<Task<HttpResponseMessage>> action,
        CancellationToken cancellationToken)
    {
        int attempt = 0;
        while (true)
        {
            attempt++;
            try
            {
                HttpResponseMessage response = await action();

                // Повторяем запрос при временных серверных сбоях (502, 503, 504, 429)
                if ((response.StatusCode is HttpStatusCode.BadGateway
                        or HttpStatusCode.ServiceUnavailable
                        or HttpStatusCode.GatewayTimeout
                        or HttpStatusCode.TooManyRequests) && attempt < MaxRetries)
                {
                    int delayMs = 400 * (int)Math.Pow(2, attempt - 1);
                    Console.WriteLine($"[Повтор {attempt}/{MaxRetries}] Код {(int)response.StatusCode} ({response.StatusCode}). Повтор через {delayMs} мс...");
                    response.Dispose();
                    await Task.Delay(delayMs, cancellationToken);
                    continue;
                }

                return response;
            }
            catch (HttpRequestException ex) when (attempt < MaxRetries)
            {
                int delayMs = 400 * (int)Math.Pow(2, attempt - 1);
                Console.WriteLine($"[Повтор {attempt}/{MaxRetries}] Сетевой сбой ({ex.Message}). Повторная попытка через {delayMs} мс...");
                await Task.Delay(delayMs, cancellationToken);
            }
            catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested && attempt < MaxRetries)
            {
                int delayMs = 400 * (int)Math.Pow(2, attempt - 1);
                Console.WriteLine($"[Повтор {attempt}/{MaxRetries}] Превышен тайм-аут запроса. Повторная попытка через {delayMs} мс...");
                await Task.Delay(delayMs, cancellationToken);
            }
        }
    }

    private static async Task EnsureSuccessWithDetailsAsync(HttpResponseMessage response)
    {
        if (response.IsSuccessStatusCode)
            return;

        string errorBody = await response.Content.ReadAsStringAsync();
        string message = $"HTTP Ошибка {(int)response.StatusCode} ({response.ReasonPhrase}). Подробности: {errorBody}";
        throw new HttpRequestException(message, null, response.StatusCode);
    }
}
