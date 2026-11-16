using DieselManagement.Application.Abstractions;
using DieselManagement.Domain;
using DieselManagement.Domain.Entities;
using DieselManagement.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
namespace DieselManagement.Infrastructure.Repositories;

public sealed class DieselRepository(DieselDbContext db) : IDieselRepository
{
    public IQueryable<T> Query<T>(bool tracking=false) where T:Entity=>tracking?db.Set<T>():db.Set<T>().AsNoTracking();
    public async Task<T?> FindAsync<T>(string id,CancellationToken ct=default) where T:Entity=>await db.Set<T>().FindAsync([id],ct);
    public async Task<T> LockAsync<T>(string id,CancellationToken ct=default) where T:Entity
    {
        var table=db.Model.FindEntityType(typeof(T))?.GetTableName()??throw new InvalidOperationException("Unmapped business entity.");
        if(!System.Text.RegularExpressions.Regex.IsMatch(table,"^[a-z_]+$"))throw new InvalidOperationException("Unexpected mapped table name.");
        // Only EF's fixed model table name is composed; the record ID remains a bound parameter.
#pragma warning disable EF1003
        return (await db.Set<T>().FromSqlRaw("SELECT * FROM `"+table+"` WHERE Id={0} FOR UPDATE",id).ToListAsync(ct)).SingleOrDefault()
            ??throw new RuleException("This record no longer exists or is unavailable.");
#pragma warning restore EF1003
    }
    public Task<List<T>> ListAsync<T>(IQueryable<T> query,CancellationToken ct=default)=>query.ToListAsync(ct);
    public Task<T?> FirstAsync<T>(IQueryable<T> query,CancellationToken ct=default)=>query.FirstOrDefaultAsync(ct);
    public Task<bool> AnyAsync<T>(IQueryable<T> query,CancellationToken ct=default)=>query.AnyAsync(ct);
    public Task<int> CountAsync<T>(IQueryable<T> query,CancellationToken ct=default)=>query.CountAsync(ct);
    public void Add<T>(T entity) where T:Entity=>db.Set<T>().Add(entity);
    public async Task SaveAsync(CancellationToken ct=default)=>_ = await db.SaveChangesAsync(ct);
    public async Task<IDieselTransaction> BeginAsync(CancellationToken ct=default)=>new Transaction(db.Database.CurrentTransaction is null?await db.Database.BeginTransactionAsync(ct):null);
    public async Task<string> NumberAsync(string series,string prefix,CancellationToken ct=default)
    {
        await db.Database.ExecuteSqlInterpolatedAsync($"INSERT IGNORE INTO number_sequences(Id,Series,LastNumber,CreatedAt,Version) VALUES ({series},{series},0,UTC_TIMESTAMP(6),1)",ct);
        var sequence=await LockAsync<NumberSequence>(series,ct);sequence.LastNumber++;sequence.Version++;
        return prefix+sequence.LastNumber.ToString("D6");
    }
    private sealed class Transaction(IDbContextTransaction? transaction):IDieselTransaction
    {
        public Task CommitAsync(CancellationToken ct=default)=>transaction?.CommitAsync(ct)??Task.CompletedTask;
        public ValueTask DisposeAsync()=>transaction?.DisposeAsync()??ValueTask.CompletedTask;
    }
}
