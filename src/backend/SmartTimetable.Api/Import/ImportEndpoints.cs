using SmartTimetable.Api.Authorization;
using SmartTimetable.Domain.Identity;
using SmartTimetable.Infrastructure.Import;

namespace SmartTimetable.Api.Import;

public static class ImportEndpoints
{
    private const string ExcelType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";

    public static void MapImports(this IEndpointRouteBuilder api) => api
        .MapGet("/imports/template", () =>
            Results.File(ImportTemplate.Create(), ExcelType, "SmartTimetable-nhap-du-lieu.xlsx"))
        .RequirePermission(PermissionCodes.AcademicManage);
}
