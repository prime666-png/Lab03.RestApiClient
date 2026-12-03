namespace Lab03.RestApiClient.Services;

/// <summary>
/// Интерфейс клиента REST API согласно п. 3.3 и 3.4 задания (плюс дополнительные операции п. 2.3).
/// </summary>
public interface IApiClient<T>
{
    Task<List<T>> GetAllAsync(CancellationToken cancellationToken = default);
    Task<List<T>> GetPagedAsync(int page, int pageSize, CancellationToken cancellationToken = default);
    Task<T?> GetByIdAsync(int id, CancellationToken cancellationToken = default);
    Task<T?> CreateAsync(T entity, CancellationToken cancellationToken = default);
    Task<T?> UpdateAsync(int id, T entity, CancellationToken cancellationToken = default);
    Task<bool> DeleteAsync(int id, CancellationToken cancellationToken = default);
    Task<string> UploadFileAsync(string filePath, CancellationToken cancellationToken = default);
    void ClearCache();
}
