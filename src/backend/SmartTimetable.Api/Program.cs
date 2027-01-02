using System.Text.Json;
using System.Text.Json.Serialization;
using Serilog;
using SmartTimetable.Api.Academic;
using SmartTimetable.Api.Audit;
using SmartTimetable.Api.Authentication;
using SmartTimetable.Api.Errors;
using SmartTimetable.Api.Import;
using SmartTimetable.Api.Logging;
using SmartTimetable.Api.Users;
using SmartTimetable.Infrastructure.Academic;
using SmartTimetable.Infrastructure.Authentication;
using SmartTimetable.Infrastructure.Import;
using SmartTimetable.Infrastructure.Persistence;
using SmartTimetable.Infrastructure.Storage;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddSingleton(provider => DataPaths.Resolve(
    provider.GetRequiredService<IConfiguration>()["Storage:DataDirectory"],
    builder.Environment.ContentRootPath));
builder.Services.AddLocalLogging();
builder.Services.AddPersistence();
builder.Services.AddAccounts();
builder.Services.AddAcademic();
builder.Services.AddImport();
builder.Services.AddSessionCookie();
builder.Services.ConfigureHttpJsonOptions(options => options.SerializerOptions.Converters.Add(
    new JsonStringEnumConverter(JsonNamingPolicy.SnakeCaseUpper, allowIntegerValues: false)));
builder.Services.AddProblemDetails();
builder.Services.AddHealthChecks().AddDbContextCheck<SmartTimetableDbContext>();

var app = builder.Build();

// Logs method, path, status and duration. Query strings are left out on purpose.
app.UseSerilogRequestLogging(options =>
    options.Logger = app.Services.GetRequiredService<Serilog.ILogger>());

app.UseApiErrors();
app.UseAuthentication();
app.UseAuthorization();

app.MapHealthChecks("/health");

// Every address below /api needs a signed-in user unless it explicitly allows anonymous calls
var api = app.MapGroup("/api")
    .RequireAuthorization()
    .AddEndpointFilter(PasswordChangeFilter.InvokeAsync);
api.MapSetup();
api.MapAuthentication();
api.MapUsers();
api.MapAuditLogs();
api.MapSchoolYears();
api.MapSemesters();
api.MapCatalogue();
api.MapTeachers();
api.MapClasses();
api.MapAssignments();
api.MapPinnedLessons();
api.MapSchoolRules();
api.MapImports();

await app.Services.MigrateDatabaseAsync();
await app.RunAsync();
