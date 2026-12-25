using Serilog;
using SmartTimetable.Api.Logging;
using SmartTimetable.Infrastructure.Storage;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddSingleton(provider => DataPaths.Resolve(
    provider.GetRequiredService<IConfiguration>()["Storage:DataDirectory"],
    builder.Environment.ContentRootPath));
builder.Services.AddLocalLogging();
builder.Services.AddHealthChecks();

var app = builder.Build();

// Logs method, path, status and duration. Query strings are left out on purpose.
app.UseSerilogRequestLogging(options =>
    options.Logger = app.Services.GetRequiredService<Serilog.ILogger>());

app.MapHealthChecks("/health");

app.Run();
