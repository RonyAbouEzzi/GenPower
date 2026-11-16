using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
namespace GenPower.Admin.Fuel;
public sealed class FuelDesignTimeFactory:IDesignTimeDbContextFactory<FuelDbContext>{public FuelDbContext CreateDbContext(string[] args)=>new(new DbContextOptionsBuilder<FuelDbContext>().UseMySQL(Environment.GetEnvironmentVariable("GENPOWER_DESIGN_CONNECTION")??"Server=localhost;Database=GenPowerDb;User=root").Options);}
