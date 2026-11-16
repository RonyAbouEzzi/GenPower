using DieselManagement.Domain.Entities;
namespace DieselManagement.Application.Abstractions;
public interface IDieselTransaction : IAsyncDisposable { Task CommitAsync(CancellationToken ct=default); }
public interface IDieselRepository
{
    IQueryable<T> Query<T>(bool tracking=false) where T:Entity;
    Task<T?> FindAsync<T>(string id,CancellationToken ct=default) where T:Entity;
    Task<T> LockAsync<T>(string id,CancellationToken ct=default) where T:Entity;
    Task<List<T>> ListAsync<T>(IQueryable<T> query,CancellationToken ct=default);
    Task<T?> FirstAsync<T>(IQueryable<T> query,CancellationToken ct=default);
    Task<bool> AnyAsync<T>(IQueryable<T> query,CancellationToken ct=default);
    Task<int> CountAsync<T>(IQueryable<T> query,CancellationToken ct=default);
    void Add<T>(T entity) where T:Entity;
    Task SaveAsync(CancellationToken ct=default);
    Task<IDieselTransaction> BeginAsync(CancellationToken ct=default);
    Task<string> NumberAsync(string series,string prefix,CancellationToken ct=default);
}
