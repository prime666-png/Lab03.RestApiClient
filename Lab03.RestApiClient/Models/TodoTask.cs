using System.Text.Json.Serialization;

namespace Lab03.RestApiClient.Models;

/// <summary>
/// Сущность "Задача" (TodoTask) для работы с учебным REST API.
/// Совместима как с локальным учебным сервером, так и с публичным JSONPlaceholder (/todos).
/// </summary>
public class TodoTask
{
    [JsonPropertyName("id")]
    public int Id { get; set; }

    [JsonPropertyName("userId")]
    public int UserId { get; set; } = 1;

    [JsonPropertyName("title")]
    public string Title { get; set; } = string.Empty;

    [JsonPropertyName("completed")]
    public bool Completed { get; set; }

    public override string ToString()
    {
        string status = Completed ? "[Выполнено]" : "[В работе]";
        return $"ID: {Id,-3} | Пользователь: {UserId,-2} | Статус: {status,-11} | Название: {Title}";
    }
}
