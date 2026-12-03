# Практическая работа №3 — Разработка клиента REST API с использованием HttpClient

**Дисциплина:** Сетевое программирование  
**Решение:** `Lab03.RestApiClient.sln`  
**Проект:** `Lab03.RestApiClient`  
**Платформа:** .NET 8.0 (C#) / MS Visual Studio 2022

## 1. Цель работы
Освоить работу с протоколом HTTP и создание надёжных типизированных клиентов на C# с использованием `HttpClient`, `IHttpClientFactory`, внедрения зависимостей (`Microsoft.Extensions.DependencyInjection`), сериализации JSON (`System.Text.Json`), тайм-аутов и повторных попыток при сбоях.

## 2. Структура проекта
В корне проекта расположены:
- `Lab03.RestApiClient.sln` — файл решения для MS Visual Studio.
- `README.md` — документация и отчёт по практической работе.
- `Lab03.RestApiClient/` — проект консольного приложения:
  - `Models/TodoTask.cs` — модель сущности «Задача» (`TodoTask`) с атрибутами JSON-сериализации `[JsonPropertyName]`.
  - `Services/IApiClient.cs` — универсальный интерфейс `IApiClient<T>`, определяющий методы `GetAllAsync`, `GetByIdAsync`, `CreateAsync`, `UpdateAsync`, `DeleteAsync`, а также методы пагинации, кэширования и загрузки файла.
  - `Services/TaskApiClient.cs` — типизированный клиент REST API, реализующий `IApiClient<TodoTask>`.
  - `Server/LocalTestApiServer.cs` — встроенный локальный учебный сервер REST API для автономной демонстрации и тестирования всех CRUD-операций, пагинации и загрузки файлов.
  - `Program.cs` — настройка DI-контейнера, регистрация `AddHttpClient<IApiClient<TodoTask>, TaskApiClient>()`, интерактивное меню и режим полной автоматической демонстрации.

## 3. Выполнение требований задания
### Обязательная часть и требования к клиенту (п. 2.1, 2.2, 3)
1. **Сущность:** выбрана сущность «Задача» (`TodoTask`: `Id`, `UserId`, `Title`, `Completed`).
2. **Операции CRUD (`IApiClient`):**
   - `GetAllAsync` (`GET /todos`) — получение списка всех сущностей;
   - `GetByIdAsync` (`GET /todos/{id}`) — получение сущности по идентификатору;
   - `CreateAsync` (`POST /todos`) — создание новой сущности;
   - `UpdateAsync` (`PUT /todos/{id}`) — обновление сущности;
   - `DeleteAsync` (`DELETE /todos/{id}`) — удаление сущности.
3. **Типизированный клиент и DI:** используется `ServiceCollection` и `AddHttpClient<IApiClient<TodoTask>, TaskApiClient>()` из стандартного пакета внедрения зависимостей .NET.
4. **Сериализация JSON:** используется `System.Text.Json` (`JsonSerializer.Serialize` / `JsonSerializer.Deserialize`).
5. **Обработка ошибок сервера и тайм-ауты:** настроен `client.Timeout = TimeSpan.FromSeconds(10)`, корректно обрабатываются коды состояния `404 Not Found`, `400 Bad Request`, `5xx`, а также исключения `HttpRequestException` и `TaskCanceledException`.

### Дополнительное задание (п. 2.3)
1. **Повторные попытки при сетевых сбоях (Retry):** метод `ExecuteWithRetryAsync` выполняет до 3 попыток с экспоненциальной задержкой (`400 мс`, `800 мс`, `1600 мс`) при сетевых ошибках (`HttpRequestException`), тайм-аутах и временных кодах сервера (`502`, `503`, `504`, `429`).
2. **Кэширование GET-запросов:** результаты `GET`-запросов сохраняются в потокобезопасном кэше `ConcurrentDictionary` со сроком жизни 60 секунд и автоматически инвалидируются при `POST`, `PUT` и `DELETE`.
3. **Пагинация:** метод `GetPagedAsync(int page, int pageSize)` запрашивает данные постранично (`GET /todos?_page={page}&_limit={pageSize}`).
4. **Загрузка файла:** метод `UploadFileAsync(string filePath)` отправляет файл на сервер через `MultipartFormDataContent` (`POST /upload`).

## 4. Инструкция по запуску
### В MS Visual Studio:
1. Распакуйте архив и откройте `Lab03.RestApiClient.sln` в MS Visual Studio 2022.
2. Нажмите `F5` или `Ctrl+F5`. При запуске выберите режим `1` (встроенный локальный сервер REST API) или `2` (публичный API `https://jsonplaceholder.typicode.com/`), затем выберите пункт `9` для автоматической демонстрации всех операций или используйте пункты `1–8` вручную.

### Через .NET CLI:
```bash
dotnet build Lab03.RestApiClient.sln
dotnet run --project Lab03.RestApiClient/Lab03.RestApiClient.csproj
```
