using SmartTimetable.Api.Authorization;
using SmartTimetable.Api.Errors;
using SmartTimetable.Domain.Identity;
using SmartTimetable.Infrastructure.Import;

namespace SmartTimetable.Api.Import;

public static class ImportEndpoints
{
    private const string ExcelType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";

    public static void MapImports(this IEndpointRouteBuilder api)
    {
        var imports = api.MapGroup("/imports");
        imports.MapGet("/template", () =>
            Results.File(ImportTemplate.Create(), ExcelType, "SmartTimetable-nhap-du-lieu.xlsx"))
            .RequirePermission(PermissionCodes.AcademicManage);
        imports.MapPost("/preview", PreviewAsync).RequirePermission(PermissionCodes.AcademicManage);
    }

    /// <summary>
    /// The body is the file itself. Unlike a form with a file, other sites cannot send this content type
    /// with the session of the person.
    /// </summary>
    private static async Task<IResult> PreviewAsync(
        long semesterId, HttpRequest request, ImportService imports, CancellationToken cancellationToken)
    {
        if (request.ContentType != ExcelType)
        {
            return ApiErrors.Problem(StatusCodes.Status415UnsupportedMediaType, "not_an_excel_file");
        }

        if (request.ContentLength > ImportFileReader.MaxFileSize)
        {
            return ApiErrors.Problem(StatusCodes.Status413PayloadTooLarge, "file_too_large");
        }

        using var file = new MemoryStream();
        await request.Body.CopyToAsync(file, cancellationToken);
        file.Position = 0;
        return await imports.PreviewAsync(semesterId, file, cancellationToken) is { } plan
            ? Results.Ok(plan)
            : ApiErrors.Problem(StatusCodes.Status404NotFound, "semester_not_found");
    }
}
