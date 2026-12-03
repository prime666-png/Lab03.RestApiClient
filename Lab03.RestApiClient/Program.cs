using System.Net.Http.Headers;
using System.Text;
using Lab03.RestApiClient.Models;
using Lab03.RestApiClient.Server;
using Lab03.RestApiClient.Services;
using Microsoft.Extensions.DependencyInjection;

namespace Lab03.RestApiClient;

internal class Program
{
    private static async Task Main()
    {
        Console.OutputEncoding = Encoding.UTF8;
        Console.InputEncoding = Encoding.UTF8;

        Console.WriteLine("============================================================");
        Console.WriteLine("   Практическая работа №3 — Разработка клиента REST API");
        Console.WriteLine("============================================================");
        Console.WriteLine("Выберите режим работы REST API:");
        Console.WriteLine("  1 — Встроенный локальный учебный сервер REST API (рекомендуется, работает автономно)");
        Console.WriteLine("  2 — Публичный учебный REST API (https://jsonplaceholder.typicode.com/)");
        Console.Write("Ваш выбор (Enter для 1): ");

        string? mode = Console.ReadLine()?.Trim();
        bool usePublicApi = mode == "2";

        await using var localServer = new LocalTestApiServer(5180);
        string baseUrl;

        if (usePublicApi)
        {
            baseUrl = "https://jsonplaceholder.typicode.com/";
            Console.WriteLine($"
[Инфо] Используется публичный REST API: {baseUrl}");
        }
        else
        {
            await localServer.StartAsync();
            baseUrl = localServer.BaseUrl;
            Console.WriteLine($"
[Инфо] Запущен локальный учебный сервер REST API: {baseUrl}");
        }

        // Настройка внедрения зависимостей (DI) и типизированного клиента через IHttpClientFactory
        var services = new ServiceCollection();
        services.AddHttpClient<IApiClient<TodoTask>, TaskApiClient>(client =>
        {
            client.BaseAddress = new Uri(baseUrl);
            client.Timeout = TimeSpan.FromSeconds(10); // Поддержка тайм-аутов (п. 2.2.4)
            client.DefaultRequestHeaders.Accept.Clear();
            client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
            client.DefaultRequestHeaders.UserAgent.ParseAdd("Lab03.RestApiClient/1.0");
        });

        await using ServiceProvider serviceProvider = services.BuildServiceProvider();
        var apiClient = serviceProvider.GetRequiredService<IApiClient<TodoTask>>();

        bool exit = false;
        while (!exit)
        {
            PrintMenu();
            Console.Write("
Выберите операцию (0-9): ");
            string? choice = Console.ReadLine()?.Trim();

            try
            {
                switch (choice)
                {
                    case "1":
                        await HandleGetAllAsync(apiClient);
                        break;
                    case "2":
                        await HandleGetByIdAsync(apiClient);
                        break;
                    case "3":
                        await HandleCreateAsync(apiClient);
                        break;
                    case "4":
                        await HandleUpdateAsync(apiClient);
                        break;
                    case "5":
                        await HandleDeleteAsync(apiClient);
                        break;
                    case "6":
                        await HandlePaginationAsync(apiClient);
                        break;
                    case "7":
                        await HandleUploadFileAsync(apiClient);
                        break;
                    case "8":
                        apiClient.ClearCache();
                        Console.WriteLine("[Кэш] Кэш GET-запросов успешно очищен.");
                        break;
                    case "9":
                        await RunAutomatedDemoAsync(apiClient);
                        break;
                    case "0":
                        exit = true;
                        Console.WriteLine("Завершение работы клиента REST API.");
                        break;
                    default:
                        Console.WriteLine("Неверный пункт меню. Введите номер от 0 до 9.");
                        break;
                }
            }
            catch (HttpRequestException ex)
            {
                Console.WriteLine($"[Ошибка HTTP-запроса] {ex.Message}");
            }
            catch (TaskCanceledException)
            {
                Console.WriteLine("[Тайм-аут] Превышено допустимое время ожидания ответа от сервера.");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[Непредвиденная ошибка] {ex.Message}");
            }
        }
    }

    private static void PrintMenu()
    {
        Console.WriteLine("
------------------------- МЕНЮ КЛИЕНТА -------------------------");
        Console.WriteLine("1. Получить список всех задач (GetAllAsync + кэширование GET)");
        Console.WriteLine("2. Получить задачу по идентификатору (GetByIdAsync)");
        Console.WriteLine("3. Создать новую задачу (CreateAsync - POST)");
        Console.WriteLine("4. Обновить существующую задачу (UpdateAsync - PUT)");
        Console.WriteLine("5. Удалить задачу (DeleteAsync - DELETE)");
        Console.WriteLine("6. [Доп.] Получить список задач с пагинацией (GetPagedAsync)");
        Console.WriteLine("7. [Доп.] Загрузить файл на сервер (UploadFileAsync)");
        Console.WriteLine("8. [Доп.] Очистить кэш GET-запросов");
        Console.WriteLine("9. Выполнить полную автоматическую демонстрацию всех методов");
        Console.WriteLine("0. Выход");
        Console.WriteLine("----------------------------------------------------------------");
    }

    private static async Task HandleGetAllAsync(IApiClient<TodoTask> apiClient)
    {
        var tasks = await apiClient.GetAllAsync();
        Console.WriteLine($"
[Список сущностей] Всего получено задач: {tasks.Count}");
        foreach (var task in tasks.Take(20))
        {
            Console.WriteLine($"  {task}");
        }
        if (tasks.Count > 20)
            Console.WriteLine($"  ... и ещё {tasks.Count - 20} записей (используйте п. 6 для пагинации).");
    }

    private static async Task HandleGetByIdAsync(IApiClient<TodoTask> apiClient)
    {
        Console.Write("Введите ID задачи: ");
        if (!int.TryParse(Console.ReadLine()?.Trim(), out int id))
        {
            Console.WriteLine("Некорректный ID.");
            return;
        }

        TodoTask? task = await apiClient.GetByIdAsync(id);
        if (task != null)
        {
            Console.WriteLine($"
[Найдена сущность] {task}");
        }
    }

    private static async Task HandleCreateAsync(IApiClient<TodoTask> apiClient)
    {
        Console.Write("Введите название новой задачи: ");
        string? title = Console.ReadLine()?.Trim();
        if (string.IsNullOrWhiteSpace(title))
        {
            Console.WriteLine("Название задачи не может быть пустым.");
            return;
        }

        var newTask = new TodoTask
        {
            UserId = 1,
            Title = title,
            Completed = false
        };

        TodoTask? created = await apiClient.CreateAsync(newTask);
        if (created != null)
        {
            Console.WriteLine($"
[Создана сущность] {created}");
        }
    }

    private static async Task HandleUpdateAsync(IApiClient<TodoTask> apiClient)
    {
        Console.Write("Введите ID задачи для обновления: ");
        if (!int.TryParse(Console.ReadLine()?.Trim(), out int id))
        {
            Console.WriteLine("Некорректный ID.");
            return;
        }

        Console.Write("Введите новое название задачи: ");
        string? title = Console.ReadLine()?.Trim();
        if (string.IsNullOrWhiteSpace(title))
        {
            Console.WriteLine("Название не может быть пустым.");
            return;
        }

        Console.Write("Задача выполнена? (y/n): ");
        bool completed = Console.ReadLine()?.Trim().Equals("y", StringComparison.OrdinalIgnoreCase) == true;

        var updatedModel = new TodoTask
        {
            Id = id,
            UserId = 1,
            Title = title,
            Completed = completed
        };

        TodoTask? updated = await apiClient.UpdateAsync(id, updatedModel);
        if (updated != null)
        {
            Console.WriteLine($"
[Обновлена сущность] {updated}");
        }
    }

    private static async Task HandleDeleteAsync(IApiClient<TodoTask> apiClient)
    {
        Console.Write("Введите ID задачи для удаления: ");
        if (!int.TryParse(Console.ReadLine()?.Trim(), out int id))
        {
            Console.WriteLine("Некорректный ID.");
            return;
        }

        bool deleted = await apiClient.DeleteAsync(id);
        if (deleted)
        {
            Console.WriteLine($"
[Удаление] Задача с ID={id} успешно удалена.");
        }
    }

    private static async Task HandlePaginationAsync(IApiClient<TodoTask> apiClient)
    {
        Console.Write("Введите номер страницы (например, 1): ");
        if (!int.TryParse(Console.ReadLine()?.Trim(), out int page) || page < 1)
            page = 1;

        Console.Write("Введите размер страницы (например, 3): ");
        if (!int.TryParse(Console.ReadLine()?.Trim(), out int pageSize) || pageSize < 1)
            pageSize = 3;

        var pagedTasks = await apiClient.GetPagedAsync(page, pageSize);
        Console.WriteLine($"
[Пагинация: страница {page}, размер {pageSize}] Получено записей: {pagedTasks.Count}");
        foreach (var task in pagedTasks)
        {
            Console.WriteLine($"  {task}");
        }
    }

    private static async Task HandleUploadFileAsync(IApiClient<TodoTask> apiClient)
    {
        Console.Write("Введите путь к файлу для отправки (Enter для создания 'sample_upload.txt'): ");
        string? filePath = Console.ReadLine()?.Trim();
        if (string.IsNullOrWhiteSpace(filePath))
            filePath = "sample_upload.txt";

        string result = await apiClient.UploadFileAsync(filePath);
        Console.WriteLine($"
[Результат загрузки файла] Ответ сервера: {result}");
    }

    private static async Task RunAutomatedDemoAsync(IApiClient<TodoTask> apiClient)
    {
        Console.WriteLine("
================ АВТОМАТИЧЕСКИЙ ТЕСТ КЛИЕНТА ================");

        Console.WriteLine("
1) Вызов GetAllAsync() (первый запрос — к серверу):");
        var all = await apiClient.GetAllAsync();
        Console.WriteLine($"   Получено задач: {all.Count}");

        Console.WriteLine("
2) Повторный вызов GetAllAsync() (демонстрация кэширования GET-запросов):");
        _ = await apiClient.GetAllAsync();

        Console.WriteLine("
3) Вызов GetPagedAsync(page: 1, pageSize: 3) (демонстрация пагинации):");
        var page1 = await apiClient.GetPagedAsync(1, 3);
        foreach (var item in page1)
            Console.WriteLine($"   {item}");

        Console.WriteLine("
4) Вызов GetByIdAsync(2):");
        var single = await apiClient.GetByIdAsync(2);
        Console.WriteLine($"   Результат: {single}");

        Console.WriteLine("
5) Вызов CreateAsync() (создание новой задачи):");
        var created = await apiClient.CreateAsync(new TodoTask
        {
            UserId = 1,
            Title = "Новая задача, созданная через TaskApiClient",
            Completed = false
        });
        Console.WriteLine($"   Создано: {created}");

        int targetId = created?.Id ?? 1;
        Console.WriteLine($"
6) Вызов UpdateAsync({targetId}):");
        var updated = await apiClient.UpdateAsync(targetId, new TodoTask
        {
            Id = targetId,
            UserId = 1,
            Title = "Обновлённая задача (выполнена)",
            Completed = true
        });
        Console.WriteLine($"   Обновлено: {updated}");

        Console.WriteLine($"
7) Вызов DeleteAsync({targetId}):");
        bool isDeleted = await apiClient.DeleteAsync(targetId);
        Console.WriteLine($"   Успешно удалено: {isDeleted}");

        Console.WriteLine("
8) Проверка обработки ошибки 404 (запрос несуществующей задачи ID=9999):");
        _ = await apiClient.GetByIdAsync(9999);

        Console.WriteLine("
9) Загрузка файла на сервер через UploadFileAsync('sample_upload.txt'):");
        try
        {
            string uploadResp = await apiClient.UploadFileAsync("sample_upload.txt");
            Console.WriteLine($"   Ответ: {uploadResp}");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"   Примечание (публичный API может не поддерживать /upload): {ex.Message}");
        }

        Console.WriteLine("================ ТЕСТ УСПЕШНО ЗАВЕРШЁН ================
");
    }
}
