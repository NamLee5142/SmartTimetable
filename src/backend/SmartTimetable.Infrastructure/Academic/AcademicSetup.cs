using Microsoft.Extensions.DependencyInjection;

namespace SmartTimetable.Infrastructure.Academic;

public static class AcademicSetup
{
    public static IServiceCollection AddAcademic(this IServiceCollection services) =>
        services
        .AddScoped<SchoolCalendarService>()
        .AddScoped<CatalogueService>()
        .AddScoped<TeacherService>()
        .AddScoped<ClassService>()
        .AddScoped<AssignmentService>()
        .AddScoped<PinnedLessonService>()
        .AddScoped<SchoolRuleService>();
}
