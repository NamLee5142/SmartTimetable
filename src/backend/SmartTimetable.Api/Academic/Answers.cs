using SmartTimetable.Api.Errors;
using SmartTimetable.Infrastructure.Changes;

namespace SmartTimetable.Api.Academic;

internal static class Answers
{
    /// <param name="id">The changed record, or nothing when a new one was created.</param>
    public static IResult Saved(long? id, ChangeResult result) =>
        ApiErrors.Refusal(result)
        ?? (id is null
            ? Results.Json(new CreatedRecord(result.Id), statusCode: StatusCodes.Status201Created)
            : Results.NoContent());
}
