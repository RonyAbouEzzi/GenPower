using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
namespace DieselManagement.Infrastructure.Data;
public sealed class DieselDesignTimeFactory:IDesignTimeDbContextFactory<DieselDbContext>{public DieselDbContext CreateDbContext(string[] args)=>new(new DbContextOptionsBuilder<DieselDbContext>().UseMySQL(Environment.GetEnvironmentVariable("DIESEL_DESIGN_CONNECTION")??"Server=localhost;Database=DieselSupplyDb;User=root").Options);}
