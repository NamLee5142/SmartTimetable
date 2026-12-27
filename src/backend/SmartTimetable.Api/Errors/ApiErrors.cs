namespace SmartTimetable.Api.Errors;

/// <summary>Errors are sent as Problem Details. The user interface translates the code.</summary>
public static class ApiErrors
{
    public static IApplicationBuilder UseApiErrors(this IApplicationBuilder app) => app
        .UseExceptionHandler(new ExceptionHandlerOptions
        {
            StatusCodeSelector = error => error is BadHttpRequestException badRequest
                ? badRequest.StatusCode
                : StatusCodes.Status500InternalServerError,
        })
        .UseStatusCodePages();

    public static IResult Problem(int statusCode, string code) => Results.Problem(
        statusCode: statusCode, extensions: new Dictionary<string, object?> { ["code"] = code });

    /// <summary>Reports the fields that have an error code.</summary>
    /// <returns>Nothing when all fields are correct.</returns>
    public static IResult? Validate(params (string Field, string? Code)[] checks)
    {
        var errors = checks
            .Where(check => check.Code is not null)
            .ToDictionary(check => check.Field, check => new[] { check.Code! });
        return errors.Count == 0
            ? null
            : Results.ValidationProblem(
                errors, extensions: new Dictionary<string, object?> { ["code"] = "validation_failed" });
    }
}
