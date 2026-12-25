using Serilog;
using SmartTimetable.Api.Logging;
using SmartTimetable.Infrastructure.Persistence;
using SmartTimetable.Infrastructure.Storage;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddSingleton(provider => DataPaths.Resolve(
    provider.GetRequiredService<IConfiguration>()["Storage:DataDirectory"],
    builder.Environment.ContentRootPath));
builder.Services.AddLocalLogging();
builder.Services.AddPersistence();
builder.Services.AddHealthChecks().AddDbContextCheck<SmartTimetableDbContext>();

var app = builder.Build();

// Logs method, path, status and duration. Query strings are left out on purpose.
app.UseSerilogRequestLogging(options =>
    options.Logger = app.Services.GetRequiredService<Serilog.ILogger>());

app.MapHealthChecks("/health");

await app.Services.MigrateDatabaseAsync();
await app.RunAsync();
