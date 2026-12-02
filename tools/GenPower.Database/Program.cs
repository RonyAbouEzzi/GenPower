using System.Data.Common;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using GenPower.Admin.Fuel;
using GenPower.Client.Infrastructure.Fuel.Migrations;
using DieselManagement.Infrastructure.Data;
using MySql.Data.MySqlClient;

var root=Path.GetFullPath(args.Length>1?args[1]:Directory.GetCurrentDirectory());
if(args.Length==0)throw new InvalidOperationException("Use export-schemas or merge-legacy, followed by the solution directory.");
if(args[0]=="export-schemas"){
    using var fuel=new FuelDbContext(new DbContextOptionsBuilder<FuelDbContext>().UseMySQL("Server=localhost;Database=GenPowerDb;User=root").Options);
    using var diesel=new DieselDbContext(new DbContextOptionsBuilder<DieselDbContext>().UseMySQL("Server=localhost;Database=DieselSupplyDb;User=root").Options);
    Directory.CreateDirectory(Path.Combine(root,"database"));
    await File.WriteAllTextAsync(Path.Combine(root,"database","fuel.generated.sql"),fuel.Database.GenerateCreateScript());
    await File.WriteAllTextAsync(Path.Combine(root,"database","diesel.generated.sql"),diesel.Database.GenerateCreateScript());Console.WriteLine("Exported EF model schemas.");return;
}
if(args[0]!="merge-legacy")throw new InvalidOperationException("Unknown database operation.");
// Credentials are read from the process environment, never arguments or source files.
string Setting(string name)=>Environment.GetEnvironmentVariable(name)??throw new InvalidOperationException(name+" is required.");
await using var target=new MySqlConnection(Setting("GENPOWER_TARGET_DB"));await target.OpenAsync();
await using var admin=new MySqlConnection(Setting("GENPOWER_SOURCE_ADMIN"));await admin.OpenAsync();
await using var resident=new MySqlConnection(Setting("GENPOWER_SOURCE_CLIENT"));await resident.OpenAsync();
if(new[]{admin.Database,resident.Database}.Contains(target.Database,StringComparer.OrdinalIgnoreCase))throw new InvalidOperationException("The target must be a new database, separate from both legacy databases.");
async Task<object?> Scalar(MySqlConnection c,string sql,DbTransaction? tx=null){using var command=c.CreateCommand();command.CommandText=sql;command.Transaction=(MySqlTransaction?)tx;return await command.ExecuteScalarAsync();}
async Task Execute(MySqlConnection c,string sql,DbTransaction? tx=null){using var command=c.CreateCommand();command.CommandText=sql;command.Transaction=(MySqlTransaction?)tx;await command.ExecuteNonQueryAsync();}
string Identifier(string name)=>Regex.IsMatch(name,"^[a-zA-Z0-9_]+$")?"`"+name+"`":throw new InvalidOperationException("Unexpected database identifier.");
await Execute(target,"CREATE TABLE IF NOT EXISTS genpower_migration_history(Id varchar(80) PRIMARY KEY,CompletedAt datetime(6) NOT NULL,CountsJson longtext NOT NULL)");
if(Convert.ToInt32(await Scalar(target,"SELECT COUNT(*) FROM genpower_migration_history WHERE Id='single-host-20261116'"))>0){Console.WriteLine("The legacy migration has already completed. No data was changed.");return;}
var mappings=JsonSerializer.Deserialize<Dictionary<string,Dictionary<string,string>>>(await File.ReadAllTextAsync(Path.Combine(root,"database","legacy-table-map.json")))!;
await using var tx=await target.BeginTransactionAsync();var counts=new Dictionary<string,long>();
foreach(var group in mappings){var source=group.Key=="Admin"?admin:resident;foreach(var pair in group.Value){var sourceTable=pair.Key;var destination=pair.Value;var name=Identifier(destination);var count=Convert.ToInt64(await Scalar(target,"SELECT COUNT(*) FROM "+name,tx));
    if(destination is "catalogue_states" or "resident_catalogue_states"){if(count>1||Convert.ToInt64(await Scalar(target,"SELECT COALESCE(MAX(Version),0) FROM "+name,tx))!=0)throw new InvalidOperationException("Target catalogue already contains live data. Migration stopped.");await Execute(target,"DELETE FROM "+name,tx);}
    else if(count>0&&destination is not ("genpower_local_outbox" or "genpower_local_processed"))throw new InvalidOperationException("Target table is not empty: "+destination+". Migration stopped without committing.");
    using var query=source.CreateCommand();query.CommandText="SELECT * FROM "+Identifier(sourceTable);await using var rows=await query.ExecuteReaderAsync();var columns=Enumerable.Range(0,rows.FieldCount).Select(rows.GetName).ToArray();long copied=0;
    while(await rows.ReadAsync()){using var insert=target.CreateCommand();insert.Transaction=(MySqlTransaction)tx;insert.CommandText="INSERT INTO "+name+" ("+string.Join(",",columns.Select(Identifier))+") VALUES ("+string.Join(",",columns.Select((_,i)=>"@p"+i))+")";for(var i=0;i<columns.Length;i++)insert.Parameters.AddWithValue("@p"+i,rows.GetValue(i));
        // Both legacy inboxes may contain the same key only when their immutable message type agrees.
        if(destination is "genpower_local_outbox" or "genpower_local_processed"){
            using var existing=target.CreateCommand();existing.Transaction=(MySqlTransaction)tx;existing.CommandText="SELECT MessageType"+(destination=="genpower_local_outbox"?",Payload":"")+" FROM "+name+" WHERE Id=@id";existing.Parameters.AddWithValue("@id",rows["Id"]);await using var match=await existing.ExecuteReaderAsync();if(await match.ReadAsync()){if((string)match["MessageType"]!=(string)rows["MessageType"]||(destination=="genpower_local_outbox"&&(string)match["Payload"]!=(string)rows["Payload"]))throw new InvalidOperationException("Conflicting legacy event identifiers. No migration was committed.");copied++;continue;}}
        await insert.ExecuteNonQueryAsync();copied++;}
    counts[group.Key+"."+sourceTable]=copied;Console.WriteLine(group.Key+"."+sourceTable+": "+copied+" records verified");}}
await Execute(target, PlanGeneratorAssignments.BackfillSql, tx);
// A broker-confirmed legacy message may still be waiting in an old inbox. Replay
// source outbox entries missing from both imported processed-key tables locally.
var waiting=Convert.ToInt64(await Scalar(target,"SELECT COUNT(*) FROM genpower_local_outbox o LEFT JOIN genpower_local_processed p ON p.Id=o.Id WHERE p.Id IS NULL",tx));
await Execute(target,"UPDATE genpower_local_outbox o LEFT JOIN genpower_local_processed p ON p.Id=o.Id SET o.PublishedAt=NULL,o.Attempts=0,o.LastError=NULL WHERE p.Id IS NULL",tx);
counts["Unprocessed legacy events requeued locally"]=waiting;Console.WriteLine("Legacy events retained for local processing: "+waiting);
using(var marker=target.CreateCommand()){marker.Transaction=(MySqlTransaction)tx;marker.CommandText="INSERT INTO genpower_migration_history VALUES('single-host-20261116',UTC_TIMESTAMP(6),@counts)";marker.Parameters.AddWithValue("@counts",JsonSerializer.Serialize(counts));await marker.ExecuteNonQueryAsync();}
await tx.CommitAsync();Console.WriteLine("Migration committed. Legacy databases were not modified. Account IDs, password hashes and business records were preserved.");
