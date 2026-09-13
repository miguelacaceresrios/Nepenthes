using GymDrinks.Api.Extensions;
using GymDrinks.Application;
using GymDrinks.Infrastructure;
using GymDrinks.Infrastructure.Persistence;

var builder = WebApplication.CreateBuilder(args);

builder.Configuration.AddJsonFile("appsettings.Local.json", optional: true, reloadOnChange: true);

builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddApiServices(builder.Configuration);

var app = builder.Build();

// `dotnet GymDrinks.Api.dll migrate` aplica migraciones y seed y termina; lo usa el contenedor "migrator".
if (args.Contains("migrate", StringComparer.OrdinalIgnoreCase))
{
    await app.Services.MigrateAndSeedAsync();
    return;
}

if (app.Configuration.GetValue<bool>("Database:MigrateOnStartup"))
{
    await app.Services.MigrateAndSeedAsync();
}

app.UseApiPipeline();
app.MapApiEndpoints();

await app.RunAsync();

public partial class Program;
